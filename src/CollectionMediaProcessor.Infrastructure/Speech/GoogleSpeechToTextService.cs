using CollectionMediaProcessor.Application.Speech;
using Google.Cloud.Speech.V1;
using Microsoft.Extensions.Logging;
using AppSpeechResult = CollectionMediaProcessor.Application.Speech.SpeechRecognitionResult;

namespace CollectionMediaProcessor.Infrastructure.Speech;

/// <summary>Non-streaming Google Cloud Speech-to-Text (spec section 9).</summary>
public sealed class GoogleSpeechToTextService(SpeechClient speechClient, ILogger<GoogleSpeechToTextService> logger) : ISpeechToTextService
{
    public async Task<AppSpeechResult> RecognizeAsync(SpeechRecognitionRequest request, CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<RecognitionConfig.Types.AudioEncoding>(request.Encoding, ignoreCase: true, out var encoding))
        {
            return AppSpeechResult.Fail($"Unsupported audio encoding '{request.Encoding}'.");
        }

        await using var buffer = new MemoryStream();
        await request.AudioContent.CopyToAsync(buffer, cancellationToken);

        var config = new RecognitionConfig
        {
            Encoding = encoding,
            SampleRateHertz = request.SampleRateHertz,
            LanguageCode = request.LanguageCode,
        };
        var audio = RecognitionAudio.FromBytes(buffer.ToArray());

        RecognizeResponse response;
        try
        {
            response = await speechClient.RecognizeAsync(config, audio, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Google Speech-to-Text request failed");
            return AppSpeechResult.Fail("Couldn't understand the price. Please try again.");
        }

        var transcript = response.Results
            .SelectMany(r => r.Alternatives)
            .OrderByDescending(a => a.Confidence)
            .Select(a => a.Transcript)
            .FirstOrDefault();

        return string.IsNullOrWhiteSpace(transcript)
            ? AppSpeechResult.Fail("Couldn't understand the price. Please try again.")
            : AppSpeechResult.Ok(transcript);
    }
}
