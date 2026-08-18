using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.History;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Infrastructure.History;

/// <summary>
/// Periodically sweeps expired video history and orphaned temporary workspaces
/// (spec section 57). A failed cycle is logged and retried on the next tick rather than
/// crashing the host — cleanup must never take the application down.
/// </summary>
public sealed class CleanupBackgroundService(
    IHistoryCleanupService cleanupService,
    IOptions<MediaProcessingOptions> options,
    ILogger<CleanupBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(5, options.Value.CleanupIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var summary = await cleanupService.RunExpiredSweepAsync(stoppingToken);
                if (summary.ExpiredHistoryDeleted > 0 || summary.OrphanedWorkspacesDeleted > 0)
                {
                    logger.LogInformation(
                        "Cleanup cycle removed {ExpiredHistory} expired history record(s) and {Orphaned} orphaned workspace(s)",
                        summary.ExpiredHistoryDeleted, summary.OrphanedWorkspacesDeleted);
                }
            }
            catch (OperationCanceledException)
            {
                // Normal on shutdown.
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Cleanup cycle failed; will retry next interval");
            }
        }
    }
}
