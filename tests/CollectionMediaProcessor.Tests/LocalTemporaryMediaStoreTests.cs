using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Infrastructure.Media;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class LocalTemporaryMediaStoreTests : IDisposable
{
    private readonly string _root;
    private readonly LocalTemporaryMediaStore _store;

    public LocalTemporaryMediaStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "cmp-tests-" + Guid.NewGuid());
        var options = Options.Create(new MediaProcessingOptions { TempMediaRoot = _root });
        _store = new LocalTemporaryMediaStore(options, NullLogger<LocalTemporaryMediaStore>.Instance);
    }

    [Fact]
    public async Task CreateWorkspaceAsync_CreatesDirectoryUnderRoot()
    {
        var workspace = await _store.CreateWorkspaceAsync("job-1");

        Assert.True(Directory.Exists(workspace));
        Assert.StartsWith(Path.GetFullPath(_root), workspace, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveFileAsync_ThenOpenFileAsync_RoundTripsContent()
    {
        await _store.CreateWorkspaceAsync("job-2");
        await using (var content = new MemoryStream("hello"u8.ToArray()))
        {
            await _store.SaveFileAsync("job-2", "image-1.jpg", content);
        }

        await using var read = await _store.OpenFileAsync("job-2", "image-1.jpg");
        using var reader = new StreamReader(read);
        var text = await reader.ReadToEndAsync();

        Assert.Equal("hello", text);
    }

    [Fact]
    public async Task DeleteWorkspaceAsync_RemovesAllFiles()
    {
        await _store.CreateWorkspaceAsync("job-3");
        await using (var content = new MemoryStream("data"u8.ToArray()))
        {
            await _store.SaveFileAsync("job-3", "a.jpg", content);
        }

        await _store.DeleteWorkspaceAsync("job-3");

        Assert.False(Directory.Exists(Path.Combine(_root, "job-3")));
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("..\\escape")]
    [InlineData("a/b")]
    [InlineData("")]
    public void GetFilePath_RejectsUnsafeFileNames(string unsafeFileName)
    {
        Assert.Throws<ArgumentException>(() => _store.GetFilePath("job-4", unsafeFileName));
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("job/../../etc")]
    public void GetFilePath_RejectsUnsafeJobIds(string unsafeJobId)
    {
        Assert.Throws<ArgumentException>(() => _store.GetFilePath(unsafeJobId, "image.jpg"));
    }

    [Fact]
    public async Task DeleteOrphanedWorkspacesAsync_RemovesOnlyStaleWorkspaces()
    {
        await _store.CreateWorkspaceAsync("old-job");
        var oldDir = Path.Combine(Path.GetFullPath(_root), "old-job");
        Directory.SetLastWriteTimeUtc(oldDir, DateTime.UtcNow.AddDays(-2));

        await _store.CreateWorkspaceAsync("fresh-job");

        var deleted = await _store.DeleteOrphanedWorkspacesAsync(TimeSpan.FromHours(1));

        Assert.Equal(1, deleted);
        Assert.False(Directory.Exists(oldDir));
        Assert.True(Directory.Exists(Path.Combine(Path.GetFullPath(_root), "fresh-job")));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
