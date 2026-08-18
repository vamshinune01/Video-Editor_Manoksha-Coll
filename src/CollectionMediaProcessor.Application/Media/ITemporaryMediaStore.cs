namespace CollectionMediaProcessor.Application.Media;

/// <summary>
/// Abstraction over temporary, per-job media storage (local disk, GCS, etc.).
/// No implementation may persist data beyond a job's lifecycle.
/// </summary>
public interface ITemporaryMediaStore
{
    /// <summary>Creates an isolated temporary workspace for a job and returns its root path/identifier.</summary>
    Task<string> CreateWorkspaceAsync(string jobId, CancellationToken cancellationToken = default);

    /// <summary>Saves a file into the job's workspace and returns its stored file name — the
    /// same identifier passed back into <see cref="GetFilePath"/>, <see cref="OpenFileAsync"/>,
    /// and <see cref="DeleteFileAsync"/>. Never an absolute path.</summary>
    Task<string> SaveFileAsync(string jobId, string fileName, Stream content, CancellationToken cancellationToken = default);

    /// <summary>Opens a previously stored file for reading.</summary>
    Task<Stream> OpenFileAsync(string jobId, string fileName, CancellationToken cancellationToken = default);

    /// <summary>Returns the absolute path to a stored file, for use by processes such as FFmpeg.</summary>
    string GetFilePath(string jobId, string fileName);

    /// <summary>Deletes a single file from a job's workspace, if it exists.</summary>
    Task DeleteFileAsync(string jobId, string fileName, CancellationToken cancellationToken = default);

    /// <summary>Deletes the entire workspace and all files belonging to a job.</summary>
    Task DeleteWorkspaceAsync(string jobId, CancellationToken cancellationToken = default);

    /// <summary>Deletes workspaces older than the given age; used for orphan cleanup.</summary>
    Task<int> DeleteOrphanedWorkspacesAsync(TimeSpan olderThan, CancellationToken cancellationToken = default);
}
