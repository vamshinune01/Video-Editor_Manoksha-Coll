namespace CollectionMediaProcessor.Api.Contracts;

public sealed record SpeechPriceResponse(
    string RecognizedText,
    bool Parsed,
    ImageResponse? Image,
    string? Error);
