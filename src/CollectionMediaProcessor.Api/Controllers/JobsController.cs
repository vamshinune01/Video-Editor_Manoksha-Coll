using CollectionMediaProcessor.Api.Contracts;
using CollectionMediaProcessor.Api.Streaming;
using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Application.Video;
using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public sealed class JobsController(
    IJobManager jobManager,
    IVideoProcessor videoProcessor,
    ITemporaryMediaStore mediaStore,
    IVideoHistoryRepository historyRepository,
    IVideoObjectStore videoObjectStore,
    TimeProvider timeProvider,
    IOptions<MediaProcessingOptions> options,
    ILogger<JobsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<JobResponse>> CreateJob(CancellationToken cancellationToken)
    {
        var job = await jobManager.CreateJobAsync(cancellationToken);
        var response = JobResponse.From(job);
        return CreatedAtAction(nameof(GetJob), new { jobId = job.JobId }, response);
    }

    [HttpGet("{jobId}")]
    public async Task<ActionResult<JobResponse>> GetJob(string jobId, CancellationToken cancellationToken)
    {
        var job = await jobManager.GetJobAsync(jobId, cancellationToken);
        return Ok(JobResponse.From(job));
    }

    [HttpDelete("{jobId}")]
    public async Task<IActionResult> DeleteJob(string jobId, CancellationToken cancellationToken)
    {
        await jobManager.DeleteJobAsync(jobId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{jobId}/images")]
    [RequestSizeLimit(300 * 1024 * 1024)]
    public async Task<ActionResult<ImageResponse>> UploadImage(string jobId, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new InvalidImageException("No file was uploaded.");
        }

        await using var stream = file.OpenReadStream();
        var image = await jobManager.AddImageAsync(jobId, file.FileName, file.Length, stream, cancellationToken);
        var response = ImageResponse.From(image);
        return CreatedAtAction(nameof(GetJob), new { jobId }, response);
    }

    [HttpPut("{jobId}/images/{imageId}")]
    public async Task<ActionResult<ImageResponse>> UpdateImageMetadata(
        string jobId,
        string imageId,
        [FromBody] UpdateImageMetadataRequest request,
        CancellationToken cancellationToken)
    {
        PipelineImageStatus? status = null;
        if (request.Status is not null)
        {
            if (!Enum.TryParse<PipelineImageStatus>(request.Status, ignoreCase: true, out var parsed))
            {
                throw new ValidationException($"Unknown image status '{request.Status}'.");
            }

            status = parsed;
        }

        var update = new ImageMetadataUpdate(
            request.RawPriceText,
            request.DisplayText,
            request.PositionX,
            request.PositionY,
            request.FontSize,
            request.TextColor,
            request.BackgroundColor,
            request.FontWeight,
            request.Order,
            status,
            request.TrimStartSeconds,
            request.TrimEndSeconds);

        var image = await jobManager.UpdateImageMetadataAsync(jobId, imageId, update, cancellationToken);
        return Ok(ImageResponse.From(image));
    }

    [HttpDelete("{jobId}/images/{imageId}")]
    public async Task<IActionResult> RemoveImage(string jobId, string imageId, CancellationToken cancellationToken)
    {
        await jobManager.RemoveImageAsync(jobId, imageId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{jobId}/render")]
    public async Task<ActionResult<JobResponse>> StartRender(string jobId, CancellationToken cancellationToken)
    {
        var job = await jobManager.StartRenderAsync(jobId, cancellationToken);

        // Rendering must not block the mobile UI (spec section 18) — run it in the background
        // and let the client poll GET /api/jobs/{jobId} for status/progress.
        _ = Task.Run(async () =>
        {
            try
            {
                var progressReporter = new Progress<int>(p =>
                    jobManager.ReportRenderProgressAsync(jobId, p, CancellationToken.None).GetAwaiter().GetResult());

                var outputFile = await videoProcessor.RenderAsync(job, progressReporter, CancellationToken.None);
                await jobManager.CompleteRenderAsync(jobId, outputFile, CancellationToken.None);
                await RecordHistoryAsync(job, outputFile);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Background render failed for job {JobId}", jobId);
                var message = ex is ValidationException or VideoProcessingException
                    ? ex.Message
                    : "Video generation failed. Your images are still available in this batch.";
                await jobManager.FailRenderAsync(jobId, message, CancellationToken.None);
            }
        }, CancellationToken.None);

        return Accepted(JobResponse.From(job));
    }

    // Registers the just-completed render in short-lived history (spec section 56) — the video
    // remains retrievable via the History API for HistoryRetentionMinutes after CompletedAt.
    private async Task RecordHistoryAsync(ProcessingJob job, string outputFile)
    {
        var objectRef = await videoObjectStore.SaveAsync(job.JobId, outputFile, CancellationToken.None);
        var completedAt = timeProvider.GetUtcNow();

        var record = new VideoHistoryRecord(
            job.JobId,
            JobStatus.Completed,
            job.CreatedAt,
            completedAt,
            completedAt.AddMinutes(options.Value.HistoryRetentionMinutes),
            objectRef,
            job.Images.Count,
            job.Images.Count * options.Value.DefaultImageDurationSeconds);

        await historyRepository.UpsertAsync(record, CancellationToken.None);
    }

    [HttpGet("{jobId}/result")]
    public async Task<IActionResult> DownloadResult(string jobId, CancellationToken cancellationToken)
    {
        var job = await jobManager.GetJobAsync(jobId, cancellationToken);
        if (job.Status != JobStatus.Completed || job.OutputFile is null)
        {
            throw new ValidationException("The video is not ready yet.");
        }

        var stream = await mediaStore.OpenFileAsync(jobId, job.OutputFile, cancellationToken);
        return File(new ChunkedDownloadStream(stream), "video/mp4", "collection-batch.mp4");
    }
}
