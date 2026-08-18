using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Api.Contracts;

public sealed record HistoryItemResponse(
    string JobId,
    string Status,
    DateTimeOffset CompletedAt,
    DateTimeOffset ExpiresAt,
    int ImageCount,
    int DurationSeconds)
{
    // Intentionally omits OutputObject — never exposes the storage reference to clients.
    public static HistoryItemResponse From(VideoHistoryRecord record) => new(
        record.JobId,
        record.Status.ToString(),
        record.CompletedAt,
        record.ExpiresAt,
        record.ImageCount,
        record.DurationSeconds);
}
