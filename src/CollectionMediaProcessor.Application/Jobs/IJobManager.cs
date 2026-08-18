using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Application.Jobs;

/// <summary>
/// Owns the lifecycle of temporary processing jobs and their images. No persistence beyond
/// the job's lifetime (spec section 21) — implementations may be in-memory or otherwise.
/// </summary>
public interface IJobManager
{
    Task<ProcessingJob> CreateJobAsync(CancellationToken cancellationToken = default);

    Task<ProcessingJob> GetJobAsync(string jobId, CancellationToken cancellationToken = default);

    /// <summary>Validates and stores an uploaded image, appending it to the job's batch.</summary>
    Task<PipelineImage> AddImageAsync(
        string jobId,
        string originalFileName,
        long contentLength,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<PipelineImage> UpdateImageMetadataAsync(
        string jobId,
        string imageId,
        ImageMetadataUpdate update,
        CancellationToken cancellationToken = default);

    Task RemoveImageAsync(string jobId, string imageId, CancellationToken cancellationToken = default);

    /// <summary>Deletes the job and all of its temporary media.</summary>
    Task DeleteJobAsync(string jobId, CancellationToken cancellationToken = default);

    /// <summary>Validates the job is renderable and transitions it to Processing.</summary>
    Task<ProcessingJob> StartRenderAsync(string jobId, CancellationToken cancellationToken = default);

    Task ReportRenderProgressAsync(string jobId, int progress, CancellationToken cancellationToken = default);

    Task CompleteRenderAsync(string jobId, string outputFileName, CancellationToken cancellationToken = default);

    Task FailRenderAsync(string jobId, string error, CancellationToken cancellationToken = default);
}
