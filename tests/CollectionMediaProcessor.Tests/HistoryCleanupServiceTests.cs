using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using CollectionMediaProcessor.Infrastructure.History;
using CollectionMediaProcessor.Infrastructure.Media;
using CollectionMediaProcessor.Tests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class HistoryCleanupServiceTests : IDisposable
{
    private readonly string _root;
    private readonly InMemoryVideoHistoryRepository _historyRepository = new();
    private readonly LocalTemporaryMediaStore _mediaStore;
    private readonly LocalVideoObjectStore _videoObjectStore;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly HistoryCleanupService _cleanupService;

    public HistoryCleanupServiceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "cmp-history-tests-" + Guid.NewGuid());
        var options = Options.Create(new MediaProcessingOptions { TempMediaRoot = _root, HistoryRetentionMinutes = 10 });
        _mediaStore = new LocalTemporaryMediaStore(options, NullLogger<LocalTemporaryMediaStore>.Instance);
        _videoObjectStore = new LocalVideoObjectStore(_mediaStore);
        _cleanupService = new HistoryCleanupService(
            _historyRepository, _videoObjectStore, _mediaStore, _clock, options, NullLogger<HistoryCleanupService>.Instance);
    }

    private async Task<VideoHistoryRecord> SeedCompletedJobAsync(string jobId, DateTimeOffset completedAt, int retentionMinutes = 10)
    {
        await _mediaStore.CreateWorkspaceAsync(jobId);
        await using (var content = new MemoryStream([1, 2, 3, 4]))
        {
            await _mediaStore.SaveFileAsync(jobId, "output.mp4", content);
        }

        var record = new VideoHistoryRecord(
            jobId, JobStatus.Completed, completedAt, completedAt, completedAt.AddMinutes(retentionMinutes), "output.mp4", 3, 9);
        await _historyRepository.UpsertAsync(record);
        return record;
    }

    [Fact]
    public async Task RunExpiredSweepAsync_LeavesActiveRecordsUntouched()
    {
        await SeedCompletedJobAsync("active-job", _clock.GetUtcNow());

        var summary = await _cleanupService.RunExpiredSweepAsync();

        Assert.Equal(0, summary.ExpiredHistoryDeleted);
        Assert.NotNull(await _historyRepository.GetAsync("active-job"));
    }

    [Fact]
    public async Task RunExpiredSweepAsync_RemovesExpiredHistoryVideoAndWorkspace()
    {
        await SeedCompletedJobAsync("expired-job", _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromMinutes(11)); // past the 10-minute retention window

        var summary = await _cleanupService.RunExpiredSweepAsync();

        Assert.Equal(1, summary.ExpiredHistoryDeleted);
        Assert.Null(await _historyRepository.GetAsync("expired-job"));
        Assert.False(Directory.Exists(Path.Combine(_root, "expired-job")));
    }

    [Fact]
    public async Task RunExpiredSweepAsync_IsIdempotent_SecondRunFindsNothingToDo()
    {
        await SeedCompletedJobAsync("expired-job-2", _clock.GetUtcNow());
        _clock.Advance(TimeSpan.FromMinutes(11));

        await _cleanupService.RunExpiredSweepAsync();
        var secondRun = await _cleanupService.RunExpiredSweepAsync(); // must not throw or double-count

        Assert.Equal(0, secondRun.ExpiredHistoryDeleted);
    }

    [Fact]
    public async Task DeleteHistoryRecordAsync_UnknownJobId_DoesNotThrow()
    {
        await _cleanupService.DeleteHistoryRecordAsync("never-existed"); // idempotent
    }

    [Fact]
    public async Task DeleteHistoryRecordAsync_CalledTwice_IsIdempotent()
    {
        await SeedCompletedJobAsync("explicit-delete-job", _clock.GetUtcNow());

        await _cleanupService.DeleteHistoryRecordAsync("explicit-delete-job");
        await _cleanupService.DeleteHistoryRecordAsync("explicit-delete-job"); // must not throw

        Assert.Null(await _historyRepository.GetAsync("explicit-delete-job"));
    }

    [Fact]
    public async Task DeleteHistoryRecordAsync_SurvivesMissingVideoObjectButStillRemovesRecord()
    {
        var record = await SeedCompletedJobAsync("partial-job", _clock.GetUtcNow());
        // Simulate the video object having already been deleted out-of-band.
        await _videoObjectStore.DeleteAsync("partial-job", record.OutputObject);

        await _cleanupService.DeleteHistoryRecordAsync("partial-job"); // must not throw; must still remove the record

        Assert.Null(await _historyRepository.GetAsync("partial-job"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
