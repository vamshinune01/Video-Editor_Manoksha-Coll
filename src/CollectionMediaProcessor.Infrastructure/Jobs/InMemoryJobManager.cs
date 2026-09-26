using System.Collections.Concurrent;
using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Application.Pricing;
using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Infrastructure.Jobs;

/// <summary>
/// In-memory job manager (spec section 19/21 — no database). Jobs do not survive a process
/// restart; that is an accepted V1 trade-off since there is no history requirement.
/// </summary>
public sealed class InMemoryJobManager(
    ITemporaryMediaStore mediaStore,
    ImageFileValidator imageValidator,
    IPriceParser priceParser,
    IOptions<MediaProcessingOptions> options,
    ILogger<InMemoryJobManager> logger) : IJobManager
{
    private readonly ConcurrentDictionary<string, ProcessingJob> _jobs = new();

    public async Task<ProcessingJob> CreateJobAsync(CancellationToken cancellationToken = default)
    {
        var jobId = Guid.NewGuid().ToString("N");
        var workspace = await mediaStore.CreateWorkspaceAsync(jobId, cancellationToken);

        var job = new ProcessingJob
        {
            JobId = jobId,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            TemporaryWorkspace = workspace,
        };

        _jobs[jobId] = job;
        logger.LogInformation("Created job {JobId}", jobId);
        return job;
    }

    public Task<ProcessingJob> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
        => Task.FromResult(GetOrThrow(jobId));

    public async Task<PipelineImage> AddImageAsync(
        string jobId,
        string originalFileName,
        long contentLength,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        if (job.Images.Count >= options.Value.MaxBatchImages)
        {
            throw new BatchLimitExceededException(options.Value.MaxBatchImages);
        }

        // Content is sniffed before the size check so the size limit applied matches what the
        // bytes actually are (video gets the much larger MaxVideoSizeMb) rather than the photo
        // limit regardless of type.
        var contentCheck = await imageValidator.ValidateContentAsync(content, cancellationToken);
        if (!contentCheck.IsValid)
        {
            throw new InvalidImageException(contentCheck.Error!);
        }

        var sizeCheck = imageValidator.ValidateSize(contentLength, contentCheck.IsVideo);
        if (!sizeCheck.IsValid)
        {
            throw new InvalidImageException(sizeCheck.Error!);
        }

        var imageId = Guid.NewGuid().ToString("N");
        var storedFileName = imageId + contentCheck.DetectedExtension;
        await mediaStore.SaveFileAsync(jobId, storedFileName, content, cancellationToken);

        var image = new PipelineImage
        {
            ImageId = imageId,
            StoredFileName = storedFileName,
            OriginalFileName = Path.GetFileName(originalFileName),
            Order = job.Images.Count,
            Status = PipelineImageStatus.Pending,
            IsVideo = contentCheck.IsVideo,
        };

        lock (job)
        {
            job.Images.Add(image);
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        logger.LogInformation("Added image {ImageId} to job {JobId}", imageId, jobId);
        return image;
    }

    public Task<PipelineImage> UpdateImageMetadataAsync(
        string jobId,
        string imageId,
        ImageMetadataUpdate update,
        CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        lock (job)
        {
            var image = FindImageOrThrow(job, imageId);

            if (update.RawPriceText is not null)
            {
                var result = priceParser.Parse(update.RawPriceText);
                if (!result.Success)
                {
                    throw new ValidationException(result.Error!);
                }

                image.PriceValue = result.Price!.PriceValue;
                image.Currency = result.Price.Currency;
                image.DisplayText = result.Price.DisplayText;
            }
            else if (update.DisplayText is not null)
            {
                image.DisplayText = update.DisplayText;
            }

            if (update.PositionX.HasValue) image.PositionX = Math.Clamp(update.PositionX.Value, 0.0, 1.0);
            if (update.PositionY.HasValue) image.PositionY = Math.Clamp(update.PositionY.Value, 0.0, 1.0);
            if (update.FontSize.HasValue) image.FontSize = update.FontSize.Value;
            if (update.TextColor is not null) image.TextColor = update.TextColor;
            if (update.BackgroundColor is not null) image.BackgroundColor = update.BackgroundColor;
            if (update.FontWeight is not null) image.FontWeight = update.FontWeight;
            if (update.Order.HasValue) image.Order = update.Order.Value;
            if (update.Status.HasValue) image.Status = update.Status.Value;
            if (update.TrimStartSeconds.HasValue) image.TrimStartSeconds = Math.Max(0, update.TrimStartSeconds.Value);
            if (update.TrimEndSeconds.HasValue) image.TrimEndSeconds = update.TrimEndSeconds.Value;

            job.UpdatedAt = DateTimeOffset.UtcNow;
            return Task.FromResult(image);
        }
    }

    public async Task RemoveImageAsync(string jobId, string imageId, CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);
        string storedFileName;

        lock (job)
        {
            var image = FindImageOrThrow(job, imageId);
            storedFileName = image.StoredFileName;
            job.Images.Remove(image);
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await mediaStore.DeleteFileAsync(jobId, storedFileName, cancellationToken);
        logger.LogInformation("Removed image {ImageId} from job {JobId}", imageId, jobId);
    }

    public async Task DeleteJobAsync(string jobId, CancellationToken cancellationToken = default)
    {
        if (!_jobs.TryRemove(jobId, out _))
        {
            throw new JobNotFoundException(jobId);
        }

        await mediaStore.DeleteWorkspaceAsync(jobId, cancellationToken);
        logger.LogInformation("Deleted job {JobId}", jobId);
    }

    public Task<ProcessingJob> StartRenderAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        lock (job)
        {
            if (job.Images.Count == 0)
            {
                throw new ValidationException("This job has no images to render.");
            }

            if (job.Status == JobStatus.Processing)
            {
                throw new ValidationException("This job is already being rendered.");
            }

            if (job.Status == JobStatus.Completed)
            {
                throw new ValidationException("This job has already been rendered. Start a new batch to render again.");
            }

            job.Status = JobStatus.Processing;
            job.Progress = 0;
            job.Error = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        logger.LogInformation("Started render for job {JobId}", jobId);
        return Task.FromResult(job);
    }

    public Task ReportRenderProgressAsync(string jobId, int progress, CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        lock (job)
        {
            job.Progress = Math.Clamp(progress, 0, 100);
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        return Task.CompletedTask;
    }

    public Task CompleteRenderAsync(string jobId, string outputFileName, CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        lock (job)
        {
            job.Status = JobStatus.Completed;
            job.Progress = 100;
            job.OutputFile = outputFileName;
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        logger.LogInformation("Completed render for job {JobId}", jobId);
        return Task.CompletedTask;
    }

    public Task FailRenderAsync(string jobId, string error, CancellationToken cancellationToken = default)
    {
        var job = GetOrThrow(jobId);

        lock (job)
        {
            job.Status = JobStatus.Failed;
            job.Error = error;
            job.UpdatedAt = DateTimeOffset.UtcNow;
        }

        logger.LogWarning("Render failed for job {JobId}: {Error}", jobId, error);
        return Task.CompletedTask;
    }

    private ProcessingJob GetOrThrow(string jobId)
        => _jobs.TryGetValue(jobId, out var job) ? job : throw new JobNotFoundException(jobId);

    private static PipelineImage FindImageOrThrow(ProcessingJob job, string imageId)
        => job.Images.FirstOrDefault(i => i.ImageId == imageId) ?? throw new ImageNotFoundException(imageId);
}
