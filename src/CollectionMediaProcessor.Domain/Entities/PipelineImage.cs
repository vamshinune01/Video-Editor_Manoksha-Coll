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

    public double FontSize { get; set; } = 48;

    public string TextColor { get; set; } = "#FFFFFF";

    public string FontWeight { get; set; } = "bold";

    public PipelineImageStatus Status { get; set; } = PipelineImageStatus.Pending;
}
