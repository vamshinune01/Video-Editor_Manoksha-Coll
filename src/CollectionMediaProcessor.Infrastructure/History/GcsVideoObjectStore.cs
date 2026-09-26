using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Media;
using Google;
using Google.Cloud.Storage.V1;
using System.IO.Pipelines;
using System.Net;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// GCS-backed video object store (spec section 56.4). Objects live under a
/// "temporary-videos/{jobId}/{fileName}" prefix in a dedicated temporary bucket — never a
/// permanent archive. The bucket's own lifecycle rule is a backstop; the app-level cleanup
/// worker is the primary deletion path.
/// </summary>
public sealed class GcsVideoObjectStore(StorageClient storageClient, string bucketName, ITemporaryMediaStore mediaStore) : IVideoObjectStore
{
    private const string Prefix = "temporary-videos";

    public async Task<string> SaveAsync(string jobId, string localFileName, CancellationToken cancellationToken = default)
    {
        var objectName = $"{Prefix}/{jobId}/{localFileName}";
        await using var localStream = await mediaStore.OpenFileAsync(jobId, localFileName, cancellationToken);
        await storageClient.UploadObjectAsync(bucketName, objectName, "video/mp4", localStream, cancellationToken: cancellationToken);
        return objectName;
    }

    /// <summary>
    /// Streams the object straight through instead of buffering it into memory first: a
    /// background task pulls from GCS into one end of an in-process pipe while the HTTP
    /// response reads from the other end as bytes arrive, so the download from GCS and the
    /// upload to the client happen concurrently rather than one waiting on the other.
    /// </summary>
    public Task<Stream> OpenAsync(string jobId, string objectRef, CancellationToken cancellationToken = default)
    {
        var pipe = new Pipe();

        _ = Task.Run(async () =>
        {
            try
            {
                await storageClient.DownloadObjectAsync(
                    bucketName, objectRef, pipe.Writer.AsStream(), cancellationToken: cancellationToken);
                await pipe.Writer.CompleteAsync();
            }
            catch (Exception ex)
            {
                await pipe.Writer.CompleteAsync(ex);
            }
        });

        return Task.FromResult<Stream>(pipe.Reader.AsStream());
    }

    public async Task DeleteAsync(string jobId, string objectRef, CancellationToken cancellationToken = default)
    {
        try
        {
            await storageClient.DeleteObjectAsync(bucketName, objectRef, cancellationToken: cancellationToken);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            // Already deleted — idempotent by design (spec section 57).
        }
    }
}
