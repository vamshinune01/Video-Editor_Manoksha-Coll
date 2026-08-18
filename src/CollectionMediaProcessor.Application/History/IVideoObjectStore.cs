namespace CollectionMediaProcessor.Application.History;

/// <summary>
/// Storage for the final rendered video object during its retention window (spec section 56.4).
/// Locally this may simply reference the file already sitting in the job's temporary workspace;
/// in GCP this becomes a temporary Cloud Storage object. Never a permanent archive.
/// </summary>
public interface IVideoObjectStore
{
    /// <summary>Registers/uploads the already-rendered local file and returns its object reference.</summary>
    Task<string> SaveAsync(string jobId, string localFileName, CancellationToken cancellationToken = default);

    Task<Stream> OpenAsync(string jobId, string objectRef, CancellationToken cancellationToken = default);

    /// <summary>Deletes the object if present. No-op (not an error) if already gone.</summary>
    Task DeleteAsync(string jobId, string objectRef, CancellationToken cancellationToken = default);
}
