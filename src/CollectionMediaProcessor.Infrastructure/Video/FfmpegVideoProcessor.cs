using System.Globalization;
using System.Text;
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
        var segmentFileNames = new List<string>();

        try
        {
            for (var i = 0; i < orderedImages.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var image = orderedImages[i];

                var sourcePath = mediaStore.GetFilePath(job.JobId, image.StoredFileName);
                var segmentFileName = $"segment_{i:0000}.mp4";
                var segmentPath = mediaStore.GetFilePath(job.JobId, segmentFileName);

                string? overlayPath = null;
                if (!string.IsNullOrWhiteSpace(image.DisplayText))
                {
                    var overlayBytes = overlayRenderer.RenderOverlayPng(
                        opts.VideoWidth, opts.VideoHeight, image.DisplayText,
                        image.PositionX, image.PositionY, image.FontSize, image.TextColor, image.FontWeight);

                    var overlayFileName = $"overlay_{i:0000}.png";
                    await using (var overlayStream = new MemoryStream(overlayBytes))
                    {
                        await mediaStore.SaveFileAsync(job.JobId, overlayFileName, overlayStream, cancellationToken);
                    }

                    overlayPath = mediaStore.GetFilePath(job.JobId, overlayFileName);
                }

                await RunFfmpegAsync(BuildSegmentArgs(opts, sourcePath, overlayPath, segmentPath), cancellationToken);

                segmentFileNames.Add(segmentFileName);
                progress?.Report((int)((i + 1) / (double)orderedImages.Count * 90));
            }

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
            logger.LogError(ex, "Video rendering failed for job {JobId}", job.JobId);
            throw new VideoProcessingException(ex.Message);
        }
    }

    private async Task RunFfmpegAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        logger.LogInformation("Running ffmpeg {Arguments}", string.Join(' ', arguments));
        var timeout = TimeSpan.FromSeconds(Math.Max(5, options.Value.FfmpegTimeoutSeconds));
        await ProcessRunner.RunAsync(options.Value.FfmpegPath, arguments, cancellationToken, timeout);
    }

    private static List<string> BuildSegmentArgs(
        MediaProcessingOptions opts, string sourcePath, string? overlayPath, string segmentPath)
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
