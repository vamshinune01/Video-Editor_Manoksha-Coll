using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using Google.Cloud.Firestore;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// Firestore-backed video history repository (spec section 59). Uses the `videoHistory`
/// collection with jobId as the document ID. Stores metadata only — never binary media.
/// </summary>
public sealed class FirestoreVideoHistoryRepository : IVideoHistoryRepository
{
    private const string CollectionName = "videoHistory";

    private readonly FirestoreDb _db;

    public FirestoreVideoHistoryRepository(FirestoreDb db)
    {
        _db = db;
    }

    public async Task UpsertAsync(VideoHistoryRecord record, CancellationToken cancellationToken = default)
    {
        var doc = _db.Collection(CollectionName).Document(record.JobId);
        await doc.SetAsync(ToDocument(record), cancellationToken: cancellationToken);
    }

    public async Task<VideoHistoryRecord?> GetAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var snapshot = await _db.Collection(CollectionName).Document(jobId).GetSnapshotAsync(cancellationToken);
        return snapshot.Exists ? FromSnapshot(snapshot) : null;
    }

    public async Task<IReadOnlyList<VideoHistoryRecord>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await _db.Collection(CollectionName).GetSnapshotAsync(cancellationToken);
        return snapshot.Documents.Select(FromSnapshot).ToList();
    }

    public async Task DeleteAsync(string jobId, CancellationToken cancellationToken = default)
    {
        // Precondition-free delete: idempotent even if the document is already gone.
        await _db.Collection(CollectionName).Document(jobId).DeleteAsync(cancellationToken: cancellationToken);
    }

    private static Dictionary<string, object> ToDocument(VideoHistoryRecord record) => new()
    {
        ["jobId"] = record.JobId,
        ["status"] = record.Status.ToString(),
        ["createdAt"] = record.CreatedAt.UtcDateTime,
        ["completedAt"] = record.CompletedAt.UtcDateTime,
        ["expiresAt"] = record.ExpiresAt.UtcDateTime,
        ["outputObject"] = record.OutputObject,
        ["imageCount"] = record.ImageCount,
        ["durationSeconds"] = record.DurationSeconds,
    };

    private static VideoHistoryRecord FromSnapshot(DocumentSnapshot snapshot) => new(
        snapshot.GetValue<string>("jobId"),
        Enum.Parse<JobStatus>(snapshot.GetValue<string>("status")),
        DateTime.SpecifyKind(snapshot.GetValue<DateTime>("createdAt"), DateTimeKind.Utc),
        DateTime.SpecifyKind(snapshot.GetValue<DateTime>("completedAt"), DateTimeKind.Utc),
        DateTime.SpecifyKind(snapshot.GetValue<DateTime>("expiresAt"), DateTimeKind.Utc),
        snapshot.GetValue<string>("outputObject"),
        snapshot.GetValue<int>("imageCount"),
        snapshot.GetValue<int>("durationSeconds"));
}
