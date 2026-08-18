using CollectionMediaProcessor.Domain.ValueObjects;

namespace CollectionMediaProcessor.Application.Pricing;

public sealed record PriceParseResult(bool Success, ParsedPrice? Price, string RawText, string? Error)
{
    public static PriceParseResult Ok(ParsedPrice price, string rawText) => new(true, price, rawText, null);

    public static PriceParseResult Fail(string rawText, string error) => new(false, null, rawText, error);
}
