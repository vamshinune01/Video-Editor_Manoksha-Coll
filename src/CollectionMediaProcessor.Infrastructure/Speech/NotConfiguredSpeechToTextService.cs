using CollectionMediaProcessor.Application.Speech;

namespace CollectionMediaProcessor.Infrastructure.Speech;

/// <summary>
/// Fake speech provider for local development without GCP (spec section 50). Lets the app
/// boot and every other endpoint work normally; only voice price entry is unavailable until
/// GOOGLE_CLOUD_PROJECT (and related Gcp settings) are configured.
/// </summary>
public sealed class NotConfiguredSpeechToTextService : ISpeechToTextService
{
    public Task<SpeechRecognitionResult> RecognizeAsync(SpeechRecognitionRequest request, CancellationToken cancellationToken = default)
        => Task.FromResult(SpeechRecognitionResult.Fail(
            "Speech-to-Text is not configured for local development. Set GOOGLE_CLOUD_PROJECT to enable voice price entry."));
}
