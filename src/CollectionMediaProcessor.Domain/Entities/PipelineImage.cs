using CollectionMediaProcessor.Domain.Enums;

namespace CollectionMediaProcessor.Domain.Entities;

/// <summary>
/// One image within a batch (spec section 28). Exists only for the lifetime of its job.
/// </summary>
public sealed class PipelineImage
{
    public required string ImageId { get; init; }

    /// <summary>Server-generated file name used on disk. Never derived from client input.</summary>
    public required string StoredFileName { get; init; }

    /// <summary>Client-supplied name, for display only — never used to build a file path.</summary>
    public required string OriginalFileName { get; init; }

    public int Order { get; set; }

    public decimal? PriceValue { get; set; }

    public string? Currency { get; set; }

    public string? DisplayText { get; set; }

    /// <summary>Normalized 0.0-1.0 coordinates (spec section 29). Default: bottom-center.</summary>
    public double PositionX { get; set; } = 0.5;

    public double PositionY { get; set; } = 0.85;

    public double FontSize { get; set; } = 80;

    public string TextColor { get; set; } = "#000000";

    /// <summary>Solid price-tag backdrop behind the text. Null means no background (plain
    /// text over the video, the original look).</summary>
    public string? BackgroundColor { get; set; } = "#FFDE59";

    public string FontWeight { get; set; } = "bold";

    public PipelineImageStatus Status { get; set; } = PipelineImageStatus.Pending;

    /// <summary>Whether this item is a video clip rather than a photo.</summary>
    public bool IsVideo { get; init; }

    /// <summary>Trim window within the source video, in seconds — null for photos. The render
    /// step speeds this window up to fill the fixed segment duration rather than cutting any
    /// of it away (preserves full clip coverage, just plays faster).</summary>
    public double? TrimStartSeconds { get; set; }

    public double? TrimEndSeconds { get; set; }
}
