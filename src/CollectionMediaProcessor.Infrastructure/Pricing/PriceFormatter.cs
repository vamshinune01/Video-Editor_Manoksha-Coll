using System.Globalization;

namespace CollectionMediaProcessor.Infrastructure.Pricing;

/// <summary>Formats a numeric price into the display text shown over an image (spec section 8/42).</summary>
public static class PriceFormatter
{
    public const string CurrencySymbol = "₹";
    public const string ShippingSuffix = " + Shipping";

    public static string Format(decimal priceValue, bool shippingIncluded)
    {
        var amount = priceValue == Math.Floor(priceValue)
            ? priceValue.ToString("0", CultureInfo.InvariantCulture)
            : priceValue.ToString("0.00", CultureInfo.InvariantCulture);

        var text = CurrencySymbol + amount;
        return shippingIncluded ? text + ShippingSuffix : text;
    }
}
