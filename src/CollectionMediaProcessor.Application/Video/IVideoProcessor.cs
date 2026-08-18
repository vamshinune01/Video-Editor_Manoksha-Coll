using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Application.Video;

/// <summary>
/// Renders a job's ordered images into a single MP4 (spec section 15). Implementations own
/// the entire pipeline: per-image segment generation, text overlay compositing, and
/// concatenation. No implementation may retain output beyond the job's temporary workspace.
/// </summary>
public interface IVideoProcessor
{
    /// <summary>Returns the stored file name (within the job's workspace) of the rendered MP4.</summary>
    Task<string> RenderAsync(ProcessingJob job, IProgress<int>? progress = null, CancellationToken cancellationToken = default);
}
