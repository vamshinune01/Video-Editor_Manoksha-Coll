using System.Diagnostics;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using CollectionMediaProcessor.Infrastructure.Media;
using CollectionMediaProcessor.Infrastructure.Video;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace CollectionMediaProcessor.Tests;

/// <summary>
/// End-to-end test against the real ffmpeg/ffprobe binaries. Skips (no-ops) rather than
/// failing when they're not on PATH, so the suite stays portable across dev machines/CI.
/// </summary>
public sealed class FfmpegVideoProcessorTests : IDisposable
{
    private readonly string _root;

    public FfmpegVideoProcessorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "cmp-video-tests-" + Guid.NewGuid());
    }

    [Fact]
    public async Task RenderAsync_ConcatenatesSegmentsIntoPlayableMp4WithExpectedDurationAndResolution()
    {
        if (!IsAvailable("ffmpeg") || !IsAvailable("ffprobe"))
        {
            return;
        }

        var options = Options.Create(new MediaProcessingOptions
        {
            TempMediaRoot = _root,
            VideoWidth = 320,
            VideoHeight = 180,
            VideoFps = 24,
            DefaultImageDurationSeconds = 1,
        });

        var mediaStore = new LocalTemporaryMediaStore(options, NullLogger<LocalTemporaryMediaStore>.Instance);
        var overlayRenderer = new OverlayRenderer();
        var processor = new FfmpegVideoProcessor(mediaStore, overlayRenderer, options, NullLogger<FfmpegVideoProcessor>.Instance);

        var jobId = "test-job-1";
        await mediaStore.CreateWorkspaceAsync(jobId);

        var image1 = await SaveTestImageAsync(mediaStore, jobId, "image-1.jpg", SKColors.CornflowerBlue);
        var image2 = await SaveTestImageAsync(mediaStore, jobId, "image-2.jpg", SKColors.Firebrick);

        var job = new ProcessingJob
        {
            JobId = jobId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            TemporaryWorkspace = jobId,
        };
        job.Images.Add(new PipelineImage
        {
            ImageId = "img-1",
            StoredFileName = image1,
            OriginalFileName = "image-1.jpg",
            Order = 0,
            DisplayText = "$350 + Shipping",
            Status = PipelineImageStatus.Completed,
        });
        job.Images.Add(new PipelineImage
        {
            ImageId = "img-2",
            StoredFileName = image2,
            OriginalFileName = "image-2.jpg",
            Order = 1,
            Status = PipelineImageStatus.Completed,
        });

        var reportedProgress = new List<int>();
        var outputFileName = await processor.RenderAsync(job, new Progress<int>(p => reportedProgress.Add(p)));

        var outputPath = mediaStore.GetFilePath(jobId, outputFileName);
        Assert.True(File.Exists(outputPath));
        Assert.Contains(100, reportedProgress);

        var (width, height, duration) = await ProbeAsync(outputPath);
        Assert.Equal(320, width);
        Assert.Equal(180, height);
        Assert.InRange(duration, 1.8, 2.5); // 2 images x 1 second, allow encoder rounding
    }

    [Fact]
    public async Task RenderAsync_VideoClip_SpeedsUpTrimmedWindowToFitSegmentDuration()
    {
        if (!IsAvailable("ffmpeg") || !IsAvailable("ffprobe"))
        {
            return;
        }

        var options = Options.Create(new MediaProcessingOptions
        {
            TempMediaRoot = _root,
            VideoWidth = 320,
            VideoHeight = 180,
            VideoFps = 24,
            DefaultImageDurationSeconds = 2,
        });

        var mediaStore = new LocalTemporaryMediaStore(options, NullLogger<LocalTemporaryMediaStore>.Instance);
        var overlayRenderer = new OverlayRenderer();
        var processor = new FfmpegVideoProcessor(mediaStore, overlayRenderer, options, NullLogger<FfmpegVideoProcessor>.Instance);

        var jobId = "test-job-video";
        await mediaStore.CreateWorkspaceAsync(jobId);

        // A synthetic 6-second source clip — a real trimmed/sped-up window (0-6s trimmed to
        // the full 2s target segment, a 3x speed-up), not just a pass-through.
        var videoFileName = await GenerateTestClipAsync(mediaStore, jobId, "clip.mp4", seconds: 6);

        var job = new ProcessingJob
        {
            JobId = jobId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            TemporaryWorkspace = jobId,
        };
        job.Images.Add(new PipelineImage
        {
            ImageId = "vid-1",
            StoredFileName = videoFileName,
            OriginalFileName = "clip.mp4",
            Order = 0,
            DisplayText = "₹250 + Shipping",
            Status = PipelineImageStatus.Completed,
            IsVideo = true,
            TrimStartSeconds = 0,
            TrimEndSeconds = 6,
        });

        var outputFileName = await processor.RenderAsync(job);
        var outputPath = mediaStore.GetFilePath(jobId, outputFileName);
        Assert.True(File.Exists(outputPath));

        var (width, height, duration) = await ProbeAsync(outputPath);
        Assert.Equal(320, width);
        Assert.Equal(180, height);
        // The whole 6-second source should now play back in ~2 seconds, not the original 6 —
        // proving the window was sped up rather than merely trimmed or passed through.
        Assert.InRange(duration, 1.7, 2.4);
    }

    private static async Task<string> GenerateTestClipAsync(LocalTemporaryMediaStore mediaStore, string jobId, string fileName, int seconds)
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"cmp-testclip-{Guid.NewGuid()}.mp4");
        var startInfo = new ProcessStartInfo("ffmpeg")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in new[]
                 {
                     "-y", "-f", "lavfi", "-i", $"testsrc=duration={seconds}:size=320x180:rate=24",
                     "-pix_fmt", "yuv420p", tempPath,
                 })
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)!;
        await process.WaitForExitAsync();

        await using var stream = File.OpenRead(tempPath);
        var stored = await mediaStore.SaveFileAsync(jobId, fileName, stream);
        File.Delete(tempPath);
        return stored;
    }

    private static async Task<string> SaveTestImageAsync(LocalTemporaryMediaStore mediaStore, string jobId, string fileName, SKColor color)
    {
        using var bitmap = new SKBitmap(400, 300);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        await using var stream = new MemoryStream(data.ToArray());
        return await mediaStore.SaveFileAsync(jobId, fileName, stream);
    }

    private static bool IsAvailable(string executable)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(executable, "-version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            process?.WaitForExit(2000);
            return process is { ExitCode: 0 };
        }
        catch
        {
            return false;
        }
    }

    private static async Task<(int Width, int Height, double Duration)> ProbeAsync(string filePath)
    {
        var startInfo = new ProcessStartInfo("ffprobe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add("error");
        startInfo.ArgumentList.Add("-select_streams");
        startInfo.ArgumentList.Add("v:0");
        startInfo.ArgumentList.Add("-show_entries");
        startInfo.ArgumentList.Add("stream=width,height:format=duration");
        startInfo.ArgumentList.Add("-of");
        startInfo.ArgumentList.Add("csv=p=0");
        startInfo.ArgumentList.Add(filePath);

        using var process = Process.Start(startInfo)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var (widthStr, heightStr) = ParseWidthHeight(lines[0]);
        var duration = double.Parse(lines[1], System.Globalization.CultureInfo.InvariantCulture);
        return (int.Parse(widthStr), int.Parse(heightStr), duration);
    }

    private static (string Width, string Height) ParseWidthHeight(string csvLine)
    {
        var parts = csvLine.Split(',');
        return (parts[0], parts[1]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
