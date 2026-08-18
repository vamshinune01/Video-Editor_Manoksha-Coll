using CollectionMediaProcessor.Infrastructure.Video;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class ProcessRunnerTests
{
    [Fact]
    public async Task RunAsync_ExceedsTimeout_KillsProcessAndThrows()
    {
        // A hung ffmpeg process (e.g. fed a corrupt source file) must be killed rather than
        // left running forever — this reproduces that failure mode with a plain sleep.
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ProcessRunner.RunAsync("sleep", ["5"], CancellationToken.None, TimeSpan.FromMilliseconds(300)));

        Assert.Contains("did not finish within", ex.Message);
    }

    [Fact]
    public async Task RunAsync_CompletesWithinTimeout_Succeeds()
    {
        await ProcessRunner.RunAsync("sleep", ["0.1"], CancellationToken.None, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task RunAsync_NonZeroExitCode_ThrowsWithoutTimeout()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ProcessRunner.RunAsync("false", [], CancellationToken.None));
    }
}
