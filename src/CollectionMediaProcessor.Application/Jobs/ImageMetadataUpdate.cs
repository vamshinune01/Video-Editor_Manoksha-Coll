using CollectionMediaProcessor.Domain.Enums;

namespace CollectionMediaProcessor.Application.Jobs;

/// <summary>Partial update — only supplied (non-null) fields are applied.</summary>
public sealed record ImageMetadataUpdate(
    /// <summary>Raw voice-recognized or typed price text (e.g. "350 dollars plus shipping").
    /// When supplied, the server parses it via IPriceParser and derives PriceValue/Currency/
    /// DisplayText — takes precedence over <see cref="DisplayText"/> (spec section 10/23).</summary>
    string? RawPriceText = null,
    /// <summary>Final display text set directly by manual editing (spec section 13) — stored
    /// verbatim, not re-parsed. Ignored when <see cref="RawPriceText"/> is supplied.</summary>
    string? DisplayText = null,
    double? PositionX = null,
    double? PositionY = null,
    double? FontSize = null,
    string? TextColor = null,
    string? BackgroundColor = null,
    string? FontWeight = null,
    int? Order = null,
    PipelineImageStatus? Status = null,
    double? TrimStartSeconds = null,
    double? TrimEndSeconds = null);
