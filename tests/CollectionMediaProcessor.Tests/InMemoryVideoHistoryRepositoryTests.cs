using CollectionMediaProcessor.Domain.Entities;
using CollectionMediaProcessor.Domain.Enums;
using CollectionMediaProcessor.Infrastructure.History;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class InMemoryVideoHistoryRepositoryTests
{
    private readonly InMemoryVideoHistoryRepository _repository = new();

    private static VideoHistoryRecord MakeRecord(string jobId, DateTimeOffset completedAt) => new(
        jobId, JobStatus.Completed, completedAt, completedAt, completedAt.AddMinutes(10), "output.mp4", 3, 9);

    [Fact]
    public async Task UpsertAsync_ThenGetAsync_RoundTrips()
    {
        var record = MakeRecord("job-1", DateTimeOffset.UtcNow);
        await _repository.UpsertAsync(record);

        var fetched = await _repository.GetAsync("job-1");

        Assert.Equal(record, fetched);
    }

    [Fact]
    public async Task GetAsync_UnknownJobId_ReturnsNull()
    {
        var fetched = await _repository.GetAsync("does-not-exist");
        Assert.Null(fetched);
    }

    [Fact]
    public async Task DeleteAsync_UnknownJobId_DoesNotThrow()
    {
        await _repository.DeleteAsync("does-not-exist"); // idempotent — must not throw
    }

    [Fact]
    public async Task DeleteAsync_TwiceInARow_IsIdempotent()
    {
        await _repository.UpsertAsync(MakeRecord("job-2", DateTimeOffset.UtcNow));

        await _repository.DeleteAsync("job-2");
        await _repository.DeleteAsync("job-2"); // must not throw the second time

        Assert.Null(await _repository.GetAsync("job-2"));
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllUpsertedRecords()
    {
        await _repository.UpsertAsync(MakeRecord("job-a", DateTimeOffset.UtcNow));
        await _repository.UpsertAsync(MakeRecord("job-b", DateTimeOffset.UtcNow));

        var all = await _repository.GetAllAsync();

        Assert.Equal(2, all.Count);
    }
}
