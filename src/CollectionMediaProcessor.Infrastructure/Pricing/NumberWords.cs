namespace CollectionMediaProcessor.Infrastructure.Pricing;

/// <summary>Converts English number words ("three hundred fifty") into an integer amount.</summary>
internal static class NumberWords
{
    private static readonly Dictionary<string, int> Ones = new()
    {
        ["zero"] = 0,
        ["one"] = 1,
        ["two"] = 2,
        ["three"] = 3,
        ["four"] = 4,
        ["five"] = 5,
        ["six"] = 6,
        ["seven"] = 7,
        ["eight"] = 8,
        ["nine"] = 9,
        ["ten"] = 10,
        ["eleven"] = 11,
        ["twelve"] = 12,
        ["thirteen"] = 13,
        ["fourteen"] = 14,
        ["fifteen"] = 15,
        ["sixteen"] = 16,
        ["seventeen"] = 17,
        ["eighteen"] = 18,
        ["nineteen"] = 19,
    };

    private static readonly Dictionary<string, int> Tens = new()
    {
        ["twenty"] = 20,
        ["thirty"] = 30,
        ["forty"] = 40,
        ["fifty"] = 50,
        ["sixty"] = 60,
        ["seventy"] = 70,
        ["eighty"] = 80,
        ["ninety"] = 90,
    };

    private static readonly HashSet<string> Scales = ["hundred", "thousand"];

    internal static readonly HashSet<string> FillerWords =
        ["and", "a", "an", "the", "dollars", "dollar", "bucks", "usd"];

    /// <summary>
    /// Parses number-word tokens. Supports the standard cumulative form ("three hundred fifty")
    /// and the informal two-word shorthand common in spoken prices ("four fifty" = 450,
    /// "one twenty" = 120) when no explicit "hundred"/"thousand" is present.
    /// Fails (returns false) rather than guessing when a token isn't recognized.
    /// </summary>
    internal static bool TryParse(IReadOnlyList<string> tokens, out int value)
    {
        value = 0;
        if (tokens.Count == 0)
        {
            return false;
        }

        var hasScale = tokens.Any(Scales.Contains);

        if (!hasScale && tokens.Count == 2 && Ones.TryGetValue(tokens[0], out var leadDigit) && leadDigit is >= 1 and <= 9)
        {
            if (Tens.TryGetValue(tokens[1], out var tensRemainder))
            {
                value = (leadDigit * 100) + tensRemainder;
                return true;
            }

            if (Ones.TryGetValue(tokens[1], out var teenRemainder) && teenRemainder is >= 10 and <= 19)
            {
                value = (leadDigit * 100) + teenRemainder;
                return true;
            }
        }

        var current = 0;
        var total = 0;

        foreach (var token in tokens)
        {
            if (Ones.TryGetValue(token, out var onesValue))
            {
                current += onesValue;
            }
            else if (Tens.TryGetValue(token, out var tensValue))
            {
                current += tensValue;
            }
            else if (token == "hundred")
            {
                current = (current == 0 ? 1 : current) * 100;
            }
            else if (token == "thousand")
            {
                total += (current == 0 ? 1 : current) * 1000;
                current = 0;
            }
            else
            {
                return false;
            }
        }

        value = total + current;
        return true;
    }
}
