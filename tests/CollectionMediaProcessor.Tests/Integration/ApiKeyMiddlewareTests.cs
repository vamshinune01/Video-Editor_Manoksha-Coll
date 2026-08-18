using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CollectionMediaProcessor.Tests.Integration;

/// <summary>Own factory (not the shared one) — needs a different API_KEY configuration.</summary>
public sealed class ApiKeyProtectedApiFactory : WebApplicationFactory<Program>
{
    public const string ConfiguredKey = "test-key-12345";
    public readonly string TempRoot = Path.Combine(Path.GetTempPath(), "cmp-apikey-tests-" + Guid.NewGuid());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MediaProcessing:TempMediaRoot"] = TempRoot,
                ["API_KEY"] = ConfiguredKey,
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

public sealed class ApiKeyMiddlewareTests : IClassFixture<ApiKeyProtectedApiFactory>
{
    private readonly HttpClient _client;

    public ApiKeyMiddlewareTests(ApiKeyProtectedApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_NeverRequiresApiKey()
    {
        var response = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CreateJob_WithoutApiKey_Returns401()
    {
        var response = await _client.PostAsync("/api/jobs", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateJob_WithWrongApiKey_Returns401()
    {
        _client.DefaultRequestHeaders.Add("X-Api-Key", "wrong-key");
        var response = await _client.PostAsync("/api/jobs", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateJob_WithCorrectApiKey_Succeeds()
    {
        _client.DefaultRequestHeaders.Add("X-Api-Key", ApiKeyProtectedApiFactory.ConfiguredKey);
        var response = await _client.PostAsync("/api/jobs", content: null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
