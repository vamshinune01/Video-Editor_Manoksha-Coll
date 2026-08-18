namespace CollectionMediaProcessor.Application.History;

public sealed record CleanupSummary(int ExpiredHistoryDeleted, int OrphanedWorkspacesDeleted);

/// <summary>
/// Orchestrates cleanup of expired video history and orphaned temporary workspaces
/// (spec section 57). Every operation must be safe to run repeatedly and must tolerate
/// any single step having already happened (idempotent; survives partial failure).
/// </summary>
public interface IHistoryCleanupService
{
    /// <summary>Finds and removes all expired history records, then sweeps orphaned workspaces.</summary>
    Task<CleanupSummary> RunExpiredSweepAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes one history record's video object, temporary workspace, and metadata.
    /// Used both by explicit early deletion and by the expired sweep. Idempotent.
    /// </summary>
    Task DeleteHistoryRecordAsync(string jobId, CancellationToken cancellationToken = default);
}
