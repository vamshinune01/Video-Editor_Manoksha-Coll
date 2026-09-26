using CollectionMediaProcessor.Domain.Entities;

namespace CollectionMediaProcessor.Api.Contracts;

public sealed record ImageResponse(
    string ImageId,
    string OriginalFileName,
    int Order,
    decimal? PriceValue,
    string? Currency,
    string? DisplayText,
    double PositionX,
    double PositionY,
    double FontSize,
    string TextColor,
    string? BackgroundColor,
    string FontWeight,
    string Status,
    bool IsVideo,
    double? TrimStartSeconds,
    double? TrimEndSeconds)
{
    public static ImageResponse From(PipelineImage image) => new(
        image.ImageId,
        image.OriginalFileName,
        image.Order,
        image.PriceValue,
        image.Currency,
        image.DisplayText,
        image.PositionX,
        image.PositionY,
        image.FontSize,
        image.TextColor,
        image.BackgroundColor,
        image.FontWeight,
        image.Status.ToString(),
        image.IsVideo,
        image.TrimStartSeconds,
        image.TrimEndSeconds);
}

public sealed record JobResponse(
    string JobId,
    string Status,
    int Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? Error,
    IReadOnlyList<ImageResponse> Images)
{
    // Intentionally omits TemporaryWorkspace/OutputFile server paths — never exposed to clients.
    public static JobResponse From(ProcessingJob job) => new(
        job.JobId,
        job.Status.ToString(),
        job.Progress,
        job.CreatedAt,
        job.UpdatedAt,
        job.Error,
        job.Images.OrderBy(i => i.Order).Select(ImageResponse.From).ToList());
}

public sealed record UpdateImageMetadataRequest(
    string? RawPriceText,
    string? DisplayText,
    double? PositionX,
    double? PositionY,
    double? FontSize,
    string? TextColor,
    string? BackgroundColor,
    string? FontWeight,
    int? Order,
    string? Status,
    double? TrimStartSeconds = null,
    double? TrimEndSeconds = null);
