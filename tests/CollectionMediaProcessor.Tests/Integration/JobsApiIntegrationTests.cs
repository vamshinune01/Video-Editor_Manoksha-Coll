using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CollectionMediaProcessor.Api.Contracts;
using CollectionMediaProcessor.Tests.TestSupport;
using SkiaSharp;
using Xunit;

namespace CollectionMediaProcessor.Tests.Integration;

/// <summary>
/// End-to-end tests against the real API pipeline (spec section 46 "Integration Tests" /
/// section 65 item 2) — no manual curl required to exercise these paths.
/// </summary>
public sealed class JobsApiIntegrationTests : IClassFixture<CollectionMediaProcessorApiFactory>
{
    private readonly CollectionMediaProcessorApiFactory _factory;
    private readonly HttpClient _client;

    public JobsApiIntegrationTests(CollectionMediaProcessorApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        var response = await _client.GetAsync("/api/health");
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task GetJob_UnknownJobId_Returns404()
    {
        var response = await _client.GetAsync("/api/jobs/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateJob_ThenUploadImage_ThenUpdateMetadata_Succeeds()
    {
        var job = await CreateJobAsync();

        var image = await UploadTestImageAsync(job.JobId, SKColors.CornflowerBlue);
        Assert.Equal("Pending", image.Status);

        var updateResponse = await _client.PutAsJsonAsync(
            $"/api/jobs/{job.JobId}/images/{image.ImageId}",
            new { rawPriceText = "three hundred fifty dollars plus shipping" });
        updateResponse.EnsureSuccessStatusCode();

        var updated = await updateResponse.Content.ReadFromJsonAsync<ImageResponse>();
        Assert.Equal("$350 + Shipping", updated!.DisplayText);
        Assert.Equal(350, updated.PriceValue);
    }

    [Fact]
    public async Task UploadImage_InvalidFileType_Returns400()
    {
        var job = await CreateJobAsync();

        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent("not an image"u8.ToArray());
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/plain");
        content.Add(fileContent, "file", "note.txt");

        var response = await _client.PostAsync($"/api/jobs/{job.JobId}/images", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMetadata_AmbiguousPriceText_Returns400()
    {
        var job = await CreateJobAsync();
        var image = await UploadTestImageAsync(job.JobId, SKColors.Green);

        var response = await _client.PutAsJsonAsync(
            $"/api/jobs/{job.JobId}/images/{image.ImageId}",
            new { rawPriceText = "banana" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteJob_ThenGetJob_Returns404()
    {
        var job = await CreateJobAsync();

        var deleteResponse = await _client.DeleteAsync($"/api/jobs/{job.JobId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var getResponse = await _client.GetAsync($"/api/jobs/{job.JobId}");
        Assert.Equal(HttpStatusCode.NotFound, getResponse.StatusCode);
    }

    [Fact]
    public async Task RenderJob_UnknownJobId_Returns404()
    {
        var response = await _client.PostAsync("/api/jobs/does-not-exist/render", content: null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RenderJob_NoImages_Returns400()
    {
        var job = await CreateJobAsync();

        var response = await _client.PostAsync($"/api/jobs/{job.JobId}/render", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FullRenderLifecycle_UploadPriceRenderStatusDownloadHistoryCleanup_Succeeds()
    {
        if (!ExternalTools.IsAvailable("ffmpeg"))
        {
            return; // environment lacks ffmpeg; covered elsewhere when it's present
        }

        var job = await CreateJobAsync();
        var image1 = await UploadTestImageAsync(job.JobId, SKColors.CornflowerBlue);
        await UploadTestImageAsync(job.JobId, SKColors.Firebrick);

        var priceResponse = await _client.PutAsJsonAsync(
            $"/api/jobs/{job.JobId}/images/{image1.ImageId}",
            new { rawPriceText = "two hundred twenty dollars plus shipping" });
        priceResponse.EnsureSuccessStatusCode();

        var renderResponse = await _client.PostAsync($"/api/jobs/{job.JobId}/render", content: null);
        Assert.Equal(HttpStatusCode.Accepted, renderResponse.StatusCode);

        // A second render attempt while processing must be rejected (duplicate render attempt).
        var duplicateRenderResponse = await _client.PostAsync($"/api/jobs/{job.JobId}/render", content: null);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateRenderResponse.StatusCode);

        JobResponse? finalJob = null;
        for (var i = 0; i < 30; i++)
        {
            var statusResponse = await _client.GetFromJsonAsync<JobResponse>($"/api/jobs/{job.JobId}");
            if (statusResponse!.Status is "Completed" or "Failed")
            {
                finalJob = statusResponse;
                break;
            }

            await Task.Delay(500);
        }

        Assert.NotNull(finalJob);
        Assert.Equal("Completed", finalJob!.Status);

        // Re-rendering an already-completed job must be rejected (completed-job render attempt).
        var renderAgainResponse = await _client.PostAsync($"/api/jobs/{job.JobId}/render", content: null);
        Assert.Equal(HttpStatusCode.BadRequest, renderAgainResponse.StatusCode);

        // Download via the job result endpoint.
        var resultResponse = await _client.GetAsync($"/api/jobs/{job.JobId}/result");
        resultResponse.EnsureSuccessStatusCode();
        var videoBytes = await resultResponse.Content.ReadAsByteArrayAsync();
        Assert.True(videoBytes.Length > 0);

        // The completed video must also appear in history and be downloadable from there.
        var history = await _client.GetFromJsonAsync<List<HistoryItemResponse>>("/api/history");
        Assert.Contains(history!, h => h.JobId == job.JobId);

        var historyItemResponse = await _client.GetAsync($"/api/history/{job.JobId}");
        historyItemResponse.EnsureSuccessStatusCode();

        var historyVideoResponse = await _client.GetAsync($"/api/history/{job.JobId}/video");
        historyVideoResponse.EnsureSuccessStatusCode();

        // Explicit early deletion must be idempotent — both calls succeed.
        var firstDelete = await _client.DeleteAsync($"/api/history/{job.JobId}");
        Assert.Equal(HttpStatusCode.NoContent, firstDelete.StatusCode);
        var secondDelete = await _client.DeleteAsync($"/api/history/{job.JobId}");
        Assert.Equal(HttpStatusCode.NoContent, secondDelete.StatusCode);

        var afterDeleteResponse = await _client.GetAsync($"/api/history/{job.JobId}");
        Assert.Equal(HttpStatusCode.NotFound, afterDeleteResponse.StatusCode);
    }

    private async Task<JobResponse> CreateJobAsync()
    {
        var response = await _client.PostAsync("/api/jobs", content: null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JobResponse>())!;
    }

    private async Task<ImageResponse> UploadTestImageAsync(string jobId, SKColor color)
    {
        using var bitmap = new SKBitmap(400, 300);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color);
        }

        using var skImage = SKImage.FromBitmap(bitmap);
        using var data = skImage.Encode(SKEncodedImageFormat.Jpeg, 90);

        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(data.ToArray());
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        content.Add(fileContent, "file", "test.jpg");

        var response = await _client.PostAsync($"/api/jobs/{jobId}/images", content);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ImageResponse>())!;
    }
}
