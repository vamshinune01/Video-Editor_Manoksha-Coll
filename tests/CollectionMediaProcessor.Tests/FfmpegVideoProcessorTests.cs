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
