using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Media;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// Local stand-in for the eventual GCS-backed video object store. The rendered file already
/// lives in the job's temporary workspace, so this simply references it by name rather than
/// copying — a real GCS implementation would instead upload it to a temporary bucket/prefix.
/// </summary>
public sealed class LocalVideoObjectStore(ITemporaryMediaStore mediaStore) : IVideoObjectStore
{
    public Task<string> SaveAsync(string jobId, string localFileName, CancellationToken cancellationToken = default)
        => Task.FromResult(localFileName);

    public Task<Stream> OpenAsync(string jobId, string objectRef, CancellationToken cancellationToken = default)
        => mediaStore.OpenFileAsync(jobId, objectRef, cancellationToken);

    public Task DeleteAsync(string jobId, string objectRef, CancellationToken cancellationToken = default)
        => mediaStore.DeleteFileAsync(jobId, objectRef, cancellationToken);
}
