using CollectionMediaProcessor.Api.Middleware;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.History;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Media;
using CollectionMediaProcessor.Application.Pricing;
using CollectionMediaProcessor.Application.Video;
using CollectionMediaProcessor.Infrastructure.History;
using CollectionMediaProcessor.Infrastructure.Jobs;
using CollectionMediaProcessor.Infrastructure.Media;
using CollectionMediaProcessor.Infrastructure.Pricing;
using CollectionMediaProcessor.Infrastructure.Video;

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

    static int? TryParseInt(string? value) => int.TryParse(value, out var parsed) ? parsed : null;
});

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddSingleton<ITemporaryMediaStore, LocalTemporaryMediaStore>();
builder.Services.AddSingleton<ImageFileValidator>();
builder.Services.AddSingleton<IPriceParser, PriceParser>();
builder.Services.AddSingleton<IJobManager, InMemoryJobManager>();
builder.Services.AddSingleton<OverlayRenderer>();
builder.Services.AddSingleton<IVideoProcessor, FfmpegVideoProcessor>();

// Short-lived video history (spec section 56-61) — local/in-memory fakes only.
// Real Firestore/GCS are intentionally not wired up yet (spec section 65 item 6).
builder.Services.AddSingleton<IVideoHistoryRepository, InMemoryVideoHistoryRepository>();
builder.Services.AddSingleton<IVideoObjectStore, LocalVideoObjectStore>();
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

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program;
