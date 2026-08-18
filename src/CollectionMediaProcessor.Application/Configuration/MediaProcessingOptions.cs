namespace CollectionMediaProcessor.Application.Configuration;

public sealed class MediaProcessingOptions
{
    public const string SectionName = "MediaProcessing";

    public string TempMediaRoot { get; set; } = "temp-media";

    public int MaxBatchImages { get; set; } = 40;

    public int MaxImageSizeMb { get; set; } = 25;

    public int VideoWidth { get; set; } = 1920;

    public int VideoHeight { get; set; } = 1080;

    public int VideoFps { get; set; } = 30;

    public int DefaultImageDurationSeconds { get; set; } = 3;

    public string FfmpegPath { get; set; } = "ffmpeg";

    public string FfprobePath { get; set; } = "ffprobe";

    /// <summary>How long a completed video stays in history after CompletedAt (spec section 56.2).</summary>
    public int HistoryRetentionMinutes { get; set; } = 10;

    /// <summary>How often the background cleanup worker sweeps expired history / orphaned workspaces.</summary>
    public int CleanupIntervalSeconds { get; set; } = 60;

    /// <summary>Orphaned workspace age threshold for the periodic safety-net sweep.</summary>
    public int OrphanedWorkspaceMaxAgeHours { get; set; } = 1;

    /// <summary>Per-ffmpeg-invocation timeout — guards against a hang on a corrupt/unreadable source file.</summary>
    public int FfmpegTimeoutSeconds { get; set; } = 120;

    /// <summary>Max concurrent per-image segment renders. 0 = use the container's CPU count.</summary>
    public int MaxConcurrentRenderSegments { get; set; } = 0;
}
