using CollectionMediaProcessor.Api.Middleware;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Application.Pricing;
using CollectionMediaProcessor.Application.Speech;
using CollectionMediaProcessor.Application.Video;
using CollectionMediaProcessor.Infrastructure.History;
using CollectionMediaProcessor.Infrastructure.Jobs;
using CollectionMediaProcessor.Infrastructure.Media;
using CollectionMediaProcessor.Infrastructure.Pricing;
using CollectionMediaProcessor.Infrastructure.Speech;
using CollectionMediaProcessor.Infrastructure.Video;
using Google.Cloud.Firestore;
using Google.Cloud.Speech.V1;
using Google.Cloud.Storage.V1;

var builder = WebApplication.CreateBuilder(args);

// Structured logging: JSON in non-development environments, human-readable in Development.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    if (!builder.Environment.IsDevelopment())
    {
        options.FormatterName = "json";
    }
});
if (!builder.Environment.IsDevelopment())
{
    builder.Logging.AddJsonConsole();
}

// Configuration: appsettings provides structured defaults; flat env vars (spec section 41)
// override individual values so deployment tooling can set them directly.
builder.Services.Configure<MediaProcessingOptions>(builder.Configuration.GetSection(MediaProcessingOptions.SectionName));
builder.Services.PostConfigure<MediaProcessingOptions>(options =>
{
    var config = builder.Configuration;

    options.TempMediaRoot = config["TEMP_MEDIA_ROOT"] ?? options.TempMediaRoot;
    options.MaxBatchImages = TryParseInt(config["MAX_BATCH_IMAGES"]) ?? options.MaxBatchImages;
    options.MaxImageSizeMb = TryParseInt(config["MAX_IMAGE_SIZE_MB"]) ?? options.MaxImageSizeMb;
    options.VideoWidth = TryParseInt(config["VIDEO_WIDTH"]) ?? options.VideoWidth;
    options.VideoHeight = TryParseInt(config["VIDEO_HEIGHT"]) ?? options.VideoHeight;
    options.VideoFps = TryParseInt(config["VIDEO_FPS"]) ?? options.VideoFps;
    options.DefaultImageDurationSeconds = TryParseInt(config["DEFAULT_IMAGE_DURATION_SECONDS"]) ?? options.DefaultImageDurationSeconds;
    options.FfmpegPath = config["FFMPEG_PATH"] ?? options.FfmpegPath;
    options.HistoryRetentionMinutes = TryParseInt(config["HISTORY_RETENTION_MINUTES"]) ?? options.HistoryRetentionMinutes;
    options.CleanupIntervalSeconds = TryParseInt(config["CLEANUP_INTERVAL_SECONDS"]) ?? options.CleanupIntervalSeconds;
    options.FfmpegTimeoutSeconds = TryParseInt(config["FFMPEG_TIMEOUT_SECONDS"]) ?? options.FfmpegTimeoutSeconds;
    options.MaxConcurrentRenderSegments = TryParseInt(config["MAX_CONCURRENT_RENDER_SEGMENTS"]) ?? options.MaxConcurrentRenderSegments;

    static int? TryParseInt(string? value) => int.TryParse(value, out var parsed) ? parsed : null;
});

builder.Services.Configure<GcpOptions>(builder.Configuration.GetSection(GcpOptions.SectionName));
builder.Services.PostConfigure<GcpOptions>(options =>
{
    options.ProjectId = builder.Configuration["GOOGLE_CLOUD_PROJECT"] ?? options.ProjectId;
    options.GcsBucketName = builder.Configuration["GCS_BUCKET_NAME"] ?? options.GcsBucketName;
});

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton<ITemporaryMediaStore, LocalTemporaryMediaStore>();
builder.Services.AddSingleton<ImageFileValidator>();
builder.Services.AddSingleton<IPriceParser, PriceParser>();
builder.Services.AddSingleton<IJobManager, InMemoryJobManager>();
builder.Services.AddSingleton<OverlayRenderer>();
builder.Services.AddSingleton<IVideoProcessor, FfmpegVideoProcessor>();

// Real Google Cloud services switch on when a GCP project is configured; otherwise the app
// falls back to local fakes so development works without GCP (spec section 50).
var gcpProjectId = builder.Configuration["GOOGLE_CLOUD_PROJECT"]
    ?? builder.Configuration[$"{GcpOptions.SectionName}:ProjectId"];

if (!string.IsNullOrWhiteSpace(gcpProjectId))
{
    var gcsBucketName = builder.Configuration["GCS_BUCKET_NAME"]
        ?? builder.Configuration[$"{GcpOptions.SectionName}:GcsBucketName"]
        ?? throw new InvalidOperationException("GCS_BUCKET_NAME must be set when GOOGLE_CLOUD_PROJECT is configured.");

    builder.Services.AddSingleton(FirestoreDb.Create(gcpProjectId));
    builder.Services.AddSingleton(SpeechClient.Create());
    builder.Services.AddSingleton(StorageClient.Create());

    builder.Services.AddSingleton<IVideoHistoryRepository, FirestoreVideoHistoryRepository>();
    builder.Services.AddSingleton<IVideoObjectStore>(sp => new GcsVideoObjectStore(
        sp.GetRequiredService<StorageClient>(), gcsBucketName, sp.GetRequiredService<ITemporaryMediaStore>()));
    builder.Services.AddSingleton<ISpeechToTextService, GoogleSpeechToTextService>();
}
else
{
    builder.Services.AddSingleton<IVideoHistoryRepository, InMemoryVideoHistoryRepository>();
    builder.Services.AddSingleton<IVideoObjectStore, LocalVideoObjectStore>();
    builder.Services.AddSingleton<ISpeechToTextService, NotConfiguredSpeechToTextService>();
}

builder.Services.AddSingleton<IHistoryCleanupService, HistoryCleanupService>();
builder.Services.AddHostedService<CleanupBackgroundService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();

app.UseHttpsRedirection();

app.UseMiddleware<ApiKeyMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
