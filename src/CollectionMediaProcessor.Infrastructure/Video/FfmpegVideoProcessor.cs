using System.Globalization;
using System.Text;
using System.Threading;
using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Application.Video;
using CollectionMediaProcessor.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Infrastructure.Video;

/// <summary>
/// Renders a job's ordered images into one MP4 using FFmpeg (spec section 15). Each image
/// becomes a fixed-duration segment (scaled/padded to the target canvas, with the price
/// overlay — pre-rendered as a PNG by <see cref="OverlayRenderer"/> — composited on top via
/// FFmpeg's "overlay" filter), then all segments are concatenated without re-encoding.
/// </summary>
public sealed class FfmpegVideoProcessor(
    ITemporaryMediaStore mediaStore,
    OverlayRenderer overlayRenderer,
    IOptions<MediaProcessingOptions> options,
    ILogger<FfmpegVideoProcessor> logger) : IVideoProcessor
{
    private const string OutputFileName = "output.mp4";

    public async Task<string> RenderAsync(ProcessingJob job, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var orderedImages = job.Images.OrderBy(i => i.Order).ToList();
        if (orderedImages.Count == 0)
        {
            throw new ValidationException("This job has no images to render.");
        }

        var opts = options.Value;

        // Pre-sized so concurrent completions (which may finish out of order) still land in
        // the right slot — the concat step below depends on segment order matching image order.
        var segmentFileNames = new string[orderedImages.Count];
        var completedCount = 0;

        var cpuCount = Math.Max(1, Environment.ProcessorCount);
        var maxConcurrency = opts.MaxConcurrentRenderSegments > 0
            ? opts.MaxConcurrentRenderSegments
            : cpuCount;

        // Divide available cores across concurrent processes so total thread usage matches
        // CPU count instead of each process independently trying to use all of them.
        var threadsPerProcess = Math.Max(1, cpuCount / maxConcurrency);

        try
        {
            await Parallel.ForEachAsync(
                Enumerable.Range(0, orderedImages.Count),
                new ParallelOptions { MaxDegreeOfParallelism = maxConcurrency, CancellationToken = cancellationToken },
                async (i, ct) =>
                {
                    var image = orderedImages[i];

                    var sourcePath = mediaStore.GetFilePath(job.JobId, image.StoredFileName);
                    var segmentFileName = $"segment_{i:0000}.mp4";
                    var segmentPath = mediaStore.GetFilePath(job.JobId, segmentFileName);

                    string? overlayPath = null;
                    if (!string.IsNullOrWhiteSpace(image.DisplayText))
                    {
                        var overlayBytes = overlayRenderer.RenderOverlayPng(
                            opts.VideoWidth, opts.VideoHeight, image.DisplayText,
                            image.PositionX, image.PositionY, image.FontSize, image.TextColor,
                            image.BackgroundColor, image.FontWeight);

                        var overlayFileName = $"overlay_{i:0000}.png";
                        await using (var overlayStream = new MemoryStream(overlayBytes))
                        {
                            await mediaStore.SaveFileAsync(job.JobId, overlayFileName, overlayStream, ct);
                        }

                        overlayPath = mediaStore.GetFilePath(job.JobId, overlayFileName);
                    }

                    var args = image.IsVideo
                        ? BuildVideoSegmentArgs(
                            opts, sourcePath, overlayPath, segmentPath, threadsPerProcess,
                            image.TrimStartSeconds ?? 0, image.TrimEndSeconds ?? opts.DefaultImageDurationSeconds)
                        : BuildSegmentArgs(opts, sourcePath, overlayPath, segmentPath, threadsPerProcess);
                    await RunFfmpegAsync(args, ct);

                    segmentFileNames[i] = segmentFileName;
                    var done = Interlocked.Increment(ref completedCount);
                    progress?.Report((int)(done / (double)orderedImages.Count * 90));
                });

            var concatListFileName = "concat_list.txt";
            var concatListContent = BuildConcatListContent(segmentFileNames);
            await using (var concatStream = new MemoryStream(Encoding.UTF8.GetBytes(concatListContent)))
            {
                await mediaStore.SaveFileAsync(job.JobId, concatListFileName, concatStream, cancellationToken);
            }

            var concatListPath = mediaStore.GetFilePath(job.JobId, concatListFileName);
            var outputPath = mediaStore.GetFilePath(job.JobId, OutputFileName);

            await RunFfmpegAsync(
                ["-y", "-f", "concat", "-safe", "0", "-i", concatListPath, "-c", "copy", outputPath],
                cancellationToken);

            progress?.Report(100);
            return OutputFileName;
        }
        catch (Exception ex) when (ex is not ValidationException and not OperationCanceledException)
        {
            // Parallel.ForEachAsync wraps per-segment failures in AggregateException even for
            // a single failing segment — unwrap so the VideoProcessingException message stays clean.
            var effective = ex is AggregateException { InnerExceptions.Count: 1 } agg ? agg.InnerException! : ex;
            logger.LogError(ex, "Video rendering failed for job {JobId}", job.JobId);
            throw new VideoProcessingException(effective.Message);
        }
    }

    private async Task RunFfmpegAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        logger.LogInformation("Running ffmpeg {Arguments}", string.Join(' ', arguments));
        var timeout = TimeSpan.FromSeconds(Math.Max(5, options.Value.FfmpegTimeoutSeconds));
        await ProcessRunner.RunAsync(options.Value.FfmpegPath, arguments, cancellationToken, timeout);
    }

    private static List<string> BuildSegmentArgs(
        MediaProcessingOptions opts, string sourcePath, string? overlayPath, string segmentPath, int threadsPerProcess)
    {
        var width = opts.VideoWidth;
        var height = opts.VideoHeight;
        var scalePad = FormattableString.Invariant(
            $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1");
        var duration = opts.DefaultImageDurationSeconds.ToString(CultureInfo.InvariantCulture);
        var fps = opts.VideoFps.ToString(CultureInfo.InvariantCulture);

        var args = new List<string> { "-y", "-loop", "1", "-i", sourcePath };

        if (overlayPath is not null)
        {
            args.AddRange(["-loop", "1", "-i", overlayPath]);
            args.AddRange(["-filter_complex", $"[0:v]{scalePad}[bg];[bg][1:v]overlay=0:0:format=auto[outv]"]);
            args.AddRange(["-map", "[outv]"]);
        }
        else
        {
            args.AddRange(["-vf", scalePad]);
        }

        args.AddRange([
            "-t", duration,
            "-r", fps,
            "-pix_fmt", "yuv420p",
            "-c:v", "libx264",
            "-preset", "medium",
            "-crf", "18",
            // libx264 auto-multithreads by default; since segments already render concurrently
            // (one process per available CPU), each process is pinned to one thread here to
            // avoid oversubscribing the CPU — otherwise N concurrent auto-threaded encodes
            // fight each other instead of giving a clean speedup.
            "-threads", threadsPerProcess.ToString(CultureInfo.InvariantCulture),
            "-an",
            segmentPath,
        ]);

        return args;
    }

    /// <summary>
    /// Builds a segment from a video clip instead of a still image: the trimmed [start, end)
    /// window is read from the source (nothing outside it is touched) and sped up via
    /// <c>setpts</c> so the whole window fits the fixed segment duration — the same footage
    /// plays faster rather than any of it being cut away.
    /// </summary>
    private static List<string> BuildVideoSegmentArgs(
        MediaProcessingOptions opts, string sourcePath, string? overlayPath, string segmentPath,
        int threadsPerProcess, double trimStartSeconds, double trimEndSeconds)
    {
        var width = opts.VideoWidth;
        var height = opts.VideoHeight;
        var scalePad = FormattableString.Invariant(
            $"scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1");
        var targetDuration = opts.DefaultImageDurationSeconds;
        var fps = opts.VideoFps.ToString(CultureInfo.InvariantCulture);

        // Guards against a degenerate near-zero window producing an absurd (or divide-by-zero)
        // speed multiplier — the client's trim UI enforces a sane minimum, but the render step
        // shouldn't trust that unconditionally.
        var trimmedDuration = Math.Max(0.1, trimEndSeconds - trimStartSeconds);
        var ptsMultiplier = (targetDuration / trimmedDuration).ToString("0.######", CultureInfo.InvariantCulture);

        var args = new List<string>
        {
            "-y",
            "-ss", trimStartSeconds.ToString(CultureInfo.InvariantCulture),
            "-i", sourcePath,
            "-t", trimmedDuration.ToString(CultureInfo.InvariantCulture),
        };

        var speedAndScale = FormattableString.Invariant($"[0:v]setpts={ptsMultiplier}*PTS,{scalePad}[bg]");

        string outputLabel;
        if (overlayPath is not null)
        {
            args.AddRange(["-loop", "1", "-i", overlayPath]);
            args.AddRange(["-filter_complex", $"{speedAndScale};[bg][1:v]overlay=0:0:format=auto[outv]"]);
            outputLabel = "[outv]";
        }
        else
        {
            args.AddRange(["-filter_complex", speedAndScale]);
            outputLabel = "[bg]";
        }

        args.AddRange([
            "-map", outputLabel,
            // Output-side cap: the input-side "-t" above already bounds how much source is
            // read, but this guards against rounding drift in the speed-up putting the encoded
            // output a frame or two past the target — segments must match exactly for concat.
            "-t", targetDuration.ToString(CultureInfo.InvariantCulture),
            "-r", fps,
            "-pix_fmt", "yuv420p",
            "-c:v", "libx264",
            "-preset", "medium",
            "-crf", "18",
            "-threads", threadsPerProcess.ToString(CultureInfo.InvariantCulture),
            "-an",
            segmentPath,
        ]);

        return args;
    }

    private static string BuildConcatListContent(IEnumerable<string> segmentFileNames)
    {
        var builder = new StringBuilder();
        foreach (var fileName in segmentFileNames)
        {
            builder.Append("file '").Append(fileName).Append("'\n");
        }

        return builder.ToString();
    }
}
