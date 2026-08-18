namespace CollectionMediaProcessor.Application.Speech;

/// <summary>
/// Audio → recognized text only (spec section 9). Price normalization is a separate,
/// independent responsibility handled by <see cref="Pricing.IPriceParser"/> — this interface
/// never sees or produces a structured price.
/// </summary>
public sealed record SpeechRecognitionRequest(Stream AudioContent, string Encoding, int SampleRateHertz, string LanguageCode);

public sealed record SpeechRecognitionResult(bool Success, string? RecognizedText, string? Error)
{
    public static SpeechRecognitionResult Ok(string recognizedText) => new(true, recognizedText, null);

    public static SpeechRecognitionResult Fail(string error) => new(false, null, error);
}

public interface ISpeechToTextService
{
    Task<SpeechRecognitionResult> RecognizeAsync(SpeechRecognitionRequest request, CancellationToken cancellationToken = default);
}
