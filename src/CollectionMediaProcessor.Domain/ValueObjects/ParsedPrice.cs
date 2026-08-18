namespace CollectionMediaProcessor.Domain.ValueObjects;

/// <summary>A structured price normalized from raw speech/typed text (spec section 9).</summary>
public sealed record ParsedPrice(decimal PriceValue, string Currency, bool ShippingIncluded, string DisplayText);
