using System.Globalization;
using System.Text.RegularExpressions;
using CollectionMediaProcessor.Application.Pricing;
using CollectionMediaProcessor.Domain.ValueObjects;

namespace CollectionMediaProcessor.Infrastructure.Pricing;

/// <summary>
/// Normalizes recognized speech or manually typed text into a structured price (spec section 10).
/// Speech recognition and price normalization are intentionally separate responsibilities —
/// this class has no dependency on any speech-to-text provider.
/// </summary>
public sealed partial class PriceParser : IPriceParser
{
    private const string Currency = "USD";

    public PriceParseResult Parse(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return PriceParseResult.Fail(rawText ?? string.Empty, "Couldn't understand the price. Please try again.");
        }

        var lower = rawText.Trim().ToLowerInvariant();
        var shippingIncluded = ShippingWordRegex().IsMatch(lower);

        var numberPhrase = ShippingPhraseRegex().Replace(lower, " ");
        numberPhrase = ShippingWordRegex().Replace(numberPhrase, " ").Trim();

        if (!TryExtractPrice(numberPhrase, out var priceValue))
        {
            return PriceParseResult.Fail(rawText, "Couldn't understand the price. Please try again.");
        }

        var displayText = PriceFormatter.Format(priceValue, shippingIncluded);
        var parsed = new ParsedPrice(priceValue, Currency, shippingIncluded, displayText);
        return PriceParseResult.Ok(parsed, rawText);
    }

    private static bool TryExtractPrice(string numberPhrase, out decimal priceValue)
    {
        var numericMatch = NumericRegex().Match(numberPhrase);
        if (numericMatch.Success)
        {
            var digits = numericMatch.Groups[1].Value.Replace(",", string.Empty);
            if (decimal.TryParse(digits, NumberStyles.Number, CultureInfo.InvariantCulture, out priceValue))
            {
                return true;
            }
        }

        var tokens = WordSplitRegex()
            .Split(numberPhrase)
            .Where(t => t.Length > 0 && !NumberWords.FillerWords.Contains(t))
            .ToList();

        if (NumberWords.TryParse(tokens, out var wordValue) && wordValue > 0)
        {
            priceValue = wordValue;
            return true;
        }

        priceValue = 0;
        return false;
    }

    [GeneratedRegex(@"\b(plus|with)\s+shipping\b")]
    private static partial Regex ShippingPhraseRegex();

    [GeneratedRegex(@"\bshipping\b")]
    private static partial Regex ShippingWordRegex();

    // The comma-grouped branch requires at least one ",ddd" group (`+`, not `*`): with `*`,
    // "1099" (no comma) would match the first branch as just "109" — regex alternation takes
    // the first branch that matches at all, not the one that consumes the most input, so a
    // plain 4+-digit run got silently truncated to its first three digits before ever reaching
    // the `\d+` fallback. Requiring `+` here forces genuinely comma-free digit runs to fall
    // through to that fallback instead.
    [GeneratedRegex(@"[$₹]?\s*(\d{1,3}(?:,\d{3})+(?:\.\d{1,2})?|\d+(?:\.\d{1,2})?)")]
    private static partial Regex NumericRegex();

    [GeneratedRegex(@"[^a-z]+")]
    private static partial Regex WordSplitRegex();
}
