using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CollectionMediaProcessor.Tests.Integration;

/// <summary>
/// Boots the real API in-process against an isolated temp workspace, small video settings
/// (fast renders) and a short history retention window, so integration tests run quickly
/// without touching the developer's real temp-media directory.
/// </summary>
public sealed class CollectionMediaProcessorApiFactory : WebApplicationFactory<Program>
{
    public readonly string TempRoot = Path.Combine(Path.GetTempPath(), "cmp-api-tests-" + Guid.NewGuid());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MediaProcessing:TempMediaRoot"] = TempRoot,
                ["MediaProcessing:VideoWidth"] = "320",
                ["MediaProcessing:VideoHeight"] = "180",
                ["MediaProcessing:VideoFps"] = "24",
                ["MediaProcessing:DefaultImageDurationSeconds"] = "1",
                ["MediaProcessing:HistoryRetentionMinutes"] = "10",
                ["MediaProcessing:CleanupIntervalSeconds"] = "3600", // don't race the sweep during tests
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(TempRoot))
        {
            Directory.Delete(TempRoot, recursive: true);
        }
    }
}
