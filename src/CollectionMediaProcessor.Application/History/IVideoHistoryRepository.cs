using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Application.History;

/// <summary>
/// Pure metadata storage for short-lived video history (spec section 59). Firestore is the
/// intended production implementation; never holds binary media, only references to it.
/// All operations are idempotent — a missing record is not an error.
/// </summary>
public interface IVideoHistoryRepository
{
    Task UpsertAsync(VideoHistoryRecord record, CancellationToken cancellationToken = default);

    Task<VideoHistoryRecord?> GetAsync(string jobId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VideoHistoryRecord>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Deletes the record if present. No-op (not an error) if already gone.</summary>
    Task DeleteAsync(string jobId, CancellationToken cancellationToken = default);
}
