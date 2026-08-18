using CollectionMediaProcessor.Domain.Enums;

namespace CollectionMediaProcessor.Domain.Entities;

/// <summary>
/// Short-lived metadata for a completed, still-retrievable video (spec section 56/59).
/// Never holds binary media — only a reference to where the video object lives.
/// Immutable: a new render creates a new job/record rather than mutating this one.
/// </summary>
public sealed record VideoHistoryRecord(
    string JobId,
    JobStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset CompletedAt,
    DateTimeOffset ExpiresAt,
    string OutputObject,
    int ImageCount,
    int DurationSeconds)
{
    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;
}
