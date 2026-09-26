using CollectionMediaProcessor.Infrastructure.Pricing;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class PriceParserTests
{
    private readonly PriceParser _parser = new();

    [Theory]
    // Spec section 8 examples
    [InlineData("Three hundred fifty dollars plus shipping.", 350, true, "₹350 + Shipping")]
    [InlineData("Four fifty plus shipping", 450, true, "₹450 + Shipping")]
    [InlineData("Two hundred twenty dollars plus shipping", 220, true, "₹220 + Shipping")]
    [InlineData("One twenty plus shipping", 120, true, "₹120 + Shipping")]
    // Spec section 10 example
    [InlineData("350 dollars plus shipping", 350, true, "₹350 + Shipping")]
    // Numeric variants
    [InlineData("220 dollars plus shipping", 220, true, "₹220 + Shipping")]
    [InlineData("120 dollars plus shipping", 120, true, "₹120 + Shipping")]
    [InlineData("₹350", 350, false, "₹350")]
    [InlineData("350", 350, false, "₹350")]
    // "bucks" and "with shipping" / bare "shipping"
    [InlineData("two hundred bucks with shipping", 200, true, "₹200 + Shipping")]
    [InlineData("ninety dollars shipping", 90, true, "₹90 + Shipping")]
    // No shipping mentioned at all
    [InlineData("two hundred twenty dollars", 220, false, "₹220")]
    // Decimal numeric
    [InlineData("119.99 plus shipping", 119.99, true, "₹119.99 + Shipping")]
    // Plain 4+-digit runs (e.g. a digit-by-digit spoken number transcribed as one numeral)
    // must not be truncated to their first three digits.
    [InlineData("1099 plus shipping", 1099, true, "₹1099 + Shipping")]
    [InlineData("12000", 12000, false, "₹12000")]
    [InlineData("1,099 plus shipping", 1099, true, "₹1099 + Shipping")]
    public void Parse_RecognizesSpecExamples(string input, decimal expectedValue, bool expectedShipping, string expectedDisplay)
    {
        var result = _parser.Parse(input);

        Assert.True(result.Success);
        Assert.NotNull(result.Price);
        Assert.Equal(expectedValue, result.Price!.PriceValue);
        Assert.Equal(expectedShipping, result.Price.ShippingIncluded);
        Assert.Equal(expectedDisplay, result.Price.DisplayText);
        Assert.Equal("USD", result.Price.Currency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("plus shipping")]
    [InlineData("uh I don't know maybe later")]
    [InlineData("banana")]
    public void Parse_AmbiguousOrEmptyInput_FailsWithoutGuessing(string input)
    {
        var result = _parser.Parse(input);

        Assert.False(result.Success);
        Assert.Null(result.Price);
        Assert.Equal("Couldn't understand the price. Please try again.", result.Error);
        Assert.Equal(input, result.RawText);
    }

    [Fact]
    public void Parse_PreservesOriginalRawTextOnFailure()
    {
        var result = _parser.Parse("completely unrecognizable input here");

        Assert.False(result.Success);
        Assert.Equal("completely unrecognizable input here", result.RawText);
    }
}
