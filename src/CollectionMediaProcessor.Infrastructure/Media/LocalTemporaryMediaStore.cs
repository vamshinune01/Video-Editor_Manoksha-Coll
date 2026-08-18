using System.Text.RegularExpressions;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Media;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Infrastructure.Media;

/// <summary>
/// Local-disk implementation of <see cref="ITemporaryMediaStore"/> for local development
/// and for Cloud Run deployments that use container-local temporary storage.
/// </summary>
public sealed partial class LocalTemporaryMediaStore : ITemporaryMediaStore
{
    private static readonly Regex SafeIdPattern = SafeIdRegex();

    private readonly string _root;
    private readonly ILogger<LocalTemporaryMediaStore> _logger;

    public LocalTemporaryMediaStore(IOptions<MediaProcessingOptions> options, ILogger<LocalTemporaryMediaStore> logger)
    {
        _logger = logger;
        _root = Path.GetFullPath(options.Value.TempMediaRoot);
        Directory.CreateDirectory(_root);
    }

    public Task<string> CreateWorkspaceAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var workspace = GetWorkspacePath(jobId);
        Directory.CreateDirectory(workspace);
        _logger.LogInformation("Created temporary workspace for job {JobId}", jobId);
        return Task.FromResult(workspace);
    }

    public async Task<string> SaveFileAsync(string jobId, string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var filePath = GetFilePath(jobId, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);

        await using var fileStream = File.Create(filePath);
        await content.CopyToAsync(fileStream, cancellationToken);

        return fileName;
    }

    public Task<Stream> OpenFileAsync(string jobId, string fileName, CancellationToken cancellationToken = default)
    {
        var filePath = GetFilePath(jobId, fileName);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Requested media file was not found.", fileName);
        }

        Stream stream = File.OpenRead(filePath);
        return Task.FromResult(stream);
    }

    public string GetFilePath(string jobId, string fileName)
    {
        var workspace = GetWorkspacePath(jobId);
        var safeFileName = EnsureSafeSegment(fileName, nameof(fileName));

        var fullPath = Path.GetFullPath(Path.Combine(workspace, safeFileName));
        if (!fullPath.StartsWith(workspace, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Resolved file path escapes the job workspace.");
        }

        return fullPath;
    }

    public Task DeleteFileAsync(string jobId, string fileName, CancellationToken cancellationToken = default)
    {
        var filePath = GetFilePath(jobId, fileName);
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
        }

        return Task.CompletedTask;
    }

    public Task DeleteWorkspaceAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var workspace = GetWorkspacePath(jobId);
        if (Directory.Exists(workspace))
        {
            Directory.Delete(workspace, recursive: true);
            _logger.LogInformation("Deleted temporary workspace for job {JobId}", jobId);
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteOrphanedWorkspacesAsync(TimeSpan olderThan, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - olderThan;
        var deleted = 0;

        foreach (var directory in Directory.EnumerateDirectories(_root))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Directory.GetLastWriteTimeUtc(directory) < cutoff)
            {
                Directory.Delete(directory, recursive: true);
                deleted++;
            }
        }

        if (deleted > 0)
        {
            _logger.LogInformation("Deleted {Count} orphaned temporary workspace(s)", deleted);
        }

        return Task.FromResult(deleted);
    }

    private string GetWorkspacePath(string jobId)
    {
        var safeJobId = EnsureSafeSegment(jobId, nameof(jobId));
        return Path.Combine(_root, safeJobId);
    }

    private static string EnsureSafeSegment(string value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value) || !SafeIdPattern.IsMatch(value))
        {
            throw new ArgumentException(
                "Value must be a safe path segment (letters, digits, dot, dash, underscore only; no path separators).",
                paramName);
        }

        return value;
    }

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeIdRegex();
}
