namespace CollectionMediaProcessor.Application.Pricing;

/// <summary>
/// Normalizes recognized speech (or manually typed text) into a structured price
/// (spec section 10). Independent of any speech-to-text provider.
/// </summary>
public interface IPriceParser
{
    /// <summary>
    /// Attempts to parse a price from raw text. Never guesses on ambiguous input —
    /// callers must let the user edit/retry when <see cref="PriceParseResult.Success"/> is false.
    /// </summary>
    PriceParseResult Parse(string rawText);
}
