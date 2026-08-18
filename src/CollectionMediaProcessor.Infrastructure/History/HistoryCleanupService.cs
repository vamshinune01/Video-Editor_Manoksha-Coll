using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Media;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// Sweeps expired video history and orphaned temporary workspaces (spec section 57). Every
/// deletion step is individually tolerant of "already gone" so the whole cycle — and each
/// per-record cleanup — is safe to run repeatedly and survives partial failure.
/// </summary>
public sealed class HistoryCleanupService(
    IVideoHistoryRepository historyRepository,
    IVideoObjectStore videoObjectStore,
    ITemporaryMediaStore mediaStore,
    TimeProvider timeProvider,
    IOptions<MediaProcessingOptions> options,
    ILogger<HistoryCleanupService> logger) : IHistoryCleanupService
{
    public async Task<CleanupSummary> RunExpiredSweepAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var allRecords = await historyRepository.GetAllAsync(cancellationToken);
        var expired = allRecords.Where(r => r.IsExpired(now)).ToList();

        var deletedCount = 0;
        foreach (var record in expired)
        {
            try
            {
                await DeleteHistoryRecordAsync(record.JobId, cancellationToken);
                deletedCount++;
            }
            catch (Exception ex)
            {
                // One record failing to clean up must not stop the rest (spec section 57).
                logger.LogError(ex, "Failed to clean up expired history record {JobId}; will retry next cycle", record.JobId);
            }
        }

        var maxAge = TimeSpan.FromHours(Math.Max(1, options.Value.OrphanedWorkspaceMaxAgeHours));
        var orphanedCount = await mediaStore.DeleteOrphanedWorkspacesAsync(maxAge, cancellationToken);

        return new CleanupSummary(deletedCount, orphanedCount);
    }

    public async Task DeleteHistoryRecordAsync(string jobId, CancellationToken cancellationToken = default)
    {
        var record = await historyRepository.GetAsync(jobId, cancellationToken);
        if (record is not null)
        {
            await SafeStepAsync(() => videoObjectStore.DeleteAsync(jobId, record.OutputObject, cancellationToken), jobId, "video object");
        }

        await SafeStepAsync(() => mediaStore.DeleteWorkspaceAsync(jobId, cancellationToken), jobId, "workspace");
        await SafeStepAsync(() => historyRepository.DeleteAsync(jobId, cancellationToken), jobId, "history record");
    }

    private async Task SafeStepAsync(Func<Task> step, string jobId, string what)
    {
        try
        {
            await step();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cleanup step '{Step}' failed for job {JobId} (continuing)", what, jobId);
        }
    }
}
