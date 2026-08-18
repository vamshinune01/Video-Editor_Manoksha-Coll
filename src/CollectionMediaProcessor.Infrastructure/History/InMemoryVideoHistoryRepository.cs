using System.Collections.Concurrent;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// In-memory stand-in for the eventual Firestore-backed repository (spec section 65 item 5 —
/// "local fake/in-memory implementation for tests"; real Firestore is not wired up yet).
/// </summary>
public sealed class InMemoryVideoHistoryRepository : IVideoHistoryRepository
{
    private readonly ConcurrentDictionary<string, VideoHistoryRecord> _records = new();

    public Task UpsertAsync(VideoHistoryRecord record, CancellationToken cancellationToken = default)
    {
        _records[record.JobId] = record;
        return Task.CompletedTask;
    }

    public Task<VideoHistoryRecord?> GetAsync(string jobId, CancellationToken cancellationToken = default)
        => Task.FromResult(_records.TryGetValue(jobId, out var record) ? record : null);

    public Task<IReadOnlyList<VideoHistoryRecord>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<VideoHistoryRecord>>(_records.Values.ToList());

    public Task DeleteAsync(string jobId, CancellationToken cancellationToken = default)
    {
        _records.TryRemove(jobId, out _);
        return Task.CompletedTask;
    }
}
