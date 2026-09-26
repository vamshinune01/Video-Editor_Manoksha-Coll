using CollectionMediaProcessor.Api.Contracts;
using CollectionMediaProcessor.Api.Streaming;
using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace CollectionMediaProcessor.Api.Controllers;

/// <summary>Short-lived (10-minute) recent-video history (spec section 58).</summary>
[ApiController]
[Route("api/history")]
public sealed class HistoryController(
    IVideoHistoryRepository historyRepository,
    IVideoObjectStore videoObjectStore,
    IHistoryCleanupService cleanupService,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HistoryItemResponse>>> GetRecent(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var all = await historyRepository.GetAllAsync(cancellationToken);
        var active = all
            .Where(r => !r.IsExpired(now))
            .OrderByDescending(r => r.CompletedAt)
            .Select(HistoryItemResponse.From)
            .ToList();

        return Ok(active);
    }

    [HttpGet("{jobId}")]
    public async Task<ActionResult<HistoryItemResponse>> GetItem(string jobId, CancellationToken cancellationToken)
    {
        var record = await GetActiveOrThrowAsync(jobId, cancellationToken);
        return Ok(HistoryItemResponse.From(record));
    }

    [HttpGet("{jobId}/video")]
    public async Task<IActionResult> DownloadVideo(string jobId, CancellationToken cancellationToken)
    {
        var record = await GetActiveOrThrowAsync(jobId, cancellationToken);
        var stream = await videoObjectStore.OpenAsync(jobId, record.OutputObject, cancellationToken);
        return File(new ChunkedDownloadStream(stream), "video/mp4", "collection-batch.mp4");
    }

    [HttpDelete("{jobId}")]
    public async Task<IActionResult> DeleteItem(string jobId, CancellationToken cancellationToken)
    {
        // Idempotent by design (spec section 58) — succeeds even if already expired/deleted.
        await cleanupService.DeleteHistoryRecordAsync(jobId, cancellationToken);
        return NoContent();
    }

    private async Task<VideoHistoryRecord> GetActiveOrThrowAsync(string jobId, CancellationToken cancellationToken)
    {
        var record = await historyRepository.GetAsync(jobId, cancellationToken);
        if (record is null || record.IsExpired(timeProvider.GetUtcNow()))
        {
            throw new NotFoundException($"History item '{jobId}' was not found.");
        }

        return record;
    }
}
