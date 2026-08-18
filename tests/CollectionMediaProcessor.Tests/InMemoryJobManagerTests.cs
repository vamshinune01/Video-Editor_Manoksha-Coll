using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Domain.Enums;
using CollectionMediaProcessor.Infrastructure.Jobs;
using CollectionMediaProcessor.Infrastructure.Media;
using CollectionMediaProcessor.Infrastructure.Pricing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class InMemoryJobManagerTests : IDisposable
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];

    private readonly string _root;
    private readonly InMemoryJobManager _manager;

    public InMemoryJobManagerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "cmp-jobmanager-tests-" + Guid.NewGuid());
        var options = Options.Create(new MediaProcessingOptions { TempMediaRoot = _root, MaxImageSizeMb = 25, MaxBatchImages = 2 });
        var store = new LocalTemporaryMediaStore(options, NullLogger<LocalTemporaryMediaStore>.Instance);
        var validator = new ImageFileValidator(options);
        var priceParser = new PriceParser();
        _manager = new InMemoryJobManager(store, validator, priceParser, options, NullLogger<InMemoryJobManager>.Instance);
    }

    [Fact]
    public async Task CreateJobAsync_ReturnsJobInCreatedStatus()
    {
        var job = await _manager.CreateJobAsync();

        Assert.Equal(JobStatus.Created, job.Status);
        Assert.Empty(job.Images);
    }

    [Fact]
    public async Task GetJobAsync_UnknownJobId_ThrowsJobNotFound()
    {
        await Assert.ThrowsAsync<JobNotFoundException>(() => _manager.GetJobAsync("does-not-exist"));
    }

    [Fact]
    public async Task AddImageAsync_ValidJpeg_AddsPendingImage()
    {
        var job = await _manager.CreateJobAsync();
        await using var content = new MemoryStream(JpegBytes);

        var image = await _manager.AddImageAsync(job.JobId, "photo.jpg", JpegBytes.Length, content);

        Assert.Equal(PipelineImageStatus.Pending, image.Status);
        Assert.EndsWith(".jpg", image.StoredFileName);
        Assert.Equal(0, image.Order);
    }

    [Fact]
    public async Task AddImageAsync_UnrecognizedFormat_ThrowsInvalidImage()
    {
        var job = await _manager.CreateJobAsync();
        await using var content = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);

        await Assert.ThrowsAsync<InvalidImageException>(
            () => _manager.AddImageAsync(job.JobId, "not-an-image.txt", 8, content));
    }

    [Fact]
    public async Task AddImageAsync_BeyondBatchLimit_ThrowsBatchLimitExceeded()
    {
        var job = await _manager.CreateJobAsync();

        for (var i = 0; i < 2; i++)
        {
            await using var content = new MemoryStream(JpegBytes);
            await _manager.AddImageAsync(job.JobId, $"photo{i}.jpg", JpegBytes.Length, content);
        }

        await using var overflow = new MemoryStream(JpegBytes);
        await Assert.ThrowsAsync<BatchLimitExceededException>(
            () => _manager.AddImageAsync(job.JobId, "photo-overflow.jpg", JpegBytes.Length, overflow));
    }

    [Fact]
    public async Task UpdateImageMetadataAsync_AppliesOnlySuppliedFields()
    {
        var job = await _manager.CreateJobAsync();
        await using var content = new MemoryStream(JpegBytes);
        var image = await _manager.AddImageAsync(job.JobId, "photo.jpg", JpegBytes.Length, content);

        var updated = await _manager.UpdateImageMetadataAsync(
            job.JobId, image.ImageId, new ImageMetadataUpdate(DisplayText: "$350 + Shipping"));

        Assert.Equal("$350 + Shipping", updated.DisplayText);
        Assert.Equal(0.5, updated.PositionX);
    }

    [Fact]
    public async Task RemoveImageAsync_UnknownImageId_ThrowsImageNotFound()
    {
        var job = await _manager.CreateJobAsync();

        await Assert.ThrowsAsync<ImageNotFoundException>(
            () => _manager.RemoveImageAsync(job.JobId, "does-not-exist"));
    }

    [Fact]
    public async Task DeleteJobAsync_RemovesJobFromSubsequentLookups()
    {
        var job = await _manager.CreateJobAsync();

        await _manager.DeleteJobAsync(job.JobId);

        await Assert.ThrowsAsync<JobNotFoundException>(() => _manager.GetJobAsync(job.JobId));
    }

    [Fact]
    public async Task StartRenderAsync_NoImages_ThrowsValidation()
    {
        var job = await _manager.CreateJobAsync();

        await Assert.ThrowsAsync<ValidationException>(() => _manager.StartRenderAsync(job.JobId));
    }

    [Fact]
    public async Task StartRenderAsync_ValidJob_TransitionsToProcessing()
    {
        var job = await _manager.CreateJobAsync();
        await AddValidImageAsync(job.JobId);

        var started = await _manager.StartRenderAsync(job.JobId);

        Assert.Equal(JobStatus.Processing, started.Status);
    }

    [Fact]
    public async Task StartRenderAsync_AlreadyProcessing_ThrowsValidation_DuplicateRenderAttempt()
    {
        var job = await _manager.CreateJobAsync();
        await AddValidImageAsync(job.JobId);
        await _manager.StartRenderAsync(job.JobId);

        await Assert.ThrowsAsync<ValidationException>(() => _manager.StartRenderAsync(job.JobId));
    }

    [Fact]
    public async Task StartRenderAsync_AlreadyCompleted_ThrowsValidation_CompletedJobRenderAttempt()
    {
        var job = await _manager.CreateJobAsync();
        await AddValidImageAsync(job.JobId);
        await _manager.StartRenderAsync(job.JobId);
        await _manager.CompleteRenderAsync(job.JobId, "output.mp4");

        await Assert.ThrowsAsync<ValidationException>(() => _manager.StartRenderAsync(job.JobId));
    }

    [Fact]
    public async Task StartRenderAsync_AfterFailure_AllowsRetry()
    {
        var job = await _manager.CreateJobAsync();
        await AddValidImageAsync(job.JobId);
        await _manager.StartRenderAsync(job.JobId);
        await _manager.FailRenderAsync(job.JobId, "ffmpeg exploded");

        var retried = await _manager.StartRenderAsync(job.JobId);

        Assert.Equal(JobStatus.Processing, retried.Status);
        Assert.Null(retried.Error);
    }

    [Fact]
    public async Task CompleteRenderAsync_SetsStatusProgressAndOutputFile()
    {
        var job = await _manager.CreateJobAsync();
        await AddValidImageAsync(job.JobId);
        await _manager.StartRenderAsync(job.JobId);

        await _manager.CompleteRenderAsync(job.JobId, "output.mp4");
        var completed = await _manager.GetJobAsync(job.JobId);

        Assert.Equal(JobStatus.Completed, completed.Status);
        Assert.Equal(100, completed.Progress);
        Assert.Equal("output.mp4", completed.OutputFile);
    }

    private async Task AddValidImageAsync(string jobId)
    {
        await using var content = new MemoryStream(JpegBytes);
        await _manager.AddImageAsync(jobId, "photo.jpg", JpegBytes.Length, content);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
