using CollectionMediaProcessor.Api.Contracts;
using CollectionMediaProcessor.Application.Common;
using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Jobs;
using CollectionMediaProcessor.Application.Speech;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Api.Controllers;

/// <summary>
/// Voice price entry (spec section 8/9). Speech recognition and price normalization stay
/// separate responsibilities internally (ISpeechToTextService, then the existing IPriceParser
/// path already used by PUT .../images/{imageId}) even though this is one HTTP round trip.
/// </summary>
[ApiController]
[Route("api/jobs/{jobId}/images/{imageId}")]
public sealed class SpeechController(
    ISpeechToTextService speechToTextService,
    IJobManager jobManager,
    IOptions<GcpOptions> gcpOptions) : ControllerBase
{
    [HttpPost("speech-price")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<SpeechPriceResponse>> RecognizePriceFromSpeech(
        string jobId,
        string imageId,
        IFormFile? audio,
        [FromForm] string? encoding,
        [FromForm] int? sampleRateHertz,
        CancellationToken cancellationToken)
    {
        if (audio is null || audio.Length == 0)
        {
            throw new ValidationException("No audio was uploaded.");
        }

        await using var stream = audio.OpenReadStream();
        var request = new SpeechRecognitionRequest(
            stream,
            encoding ?? "LINEAR16",
            sampleRateHertz ?? 16000,
            gcpOptions.Value.SpeechLanguageCode);

        var speechResult = await speechToTextService.RecognizeAsync(request, cancellationToken);

        // Poor recognition is a routine, expected outcome (spec section 10/32) — never a hard
        // error. The client keeps whatever was heard visible and lets the user edit/retry.
        if (!speechResult.Success || string.IsNullOrWhiteSpace(speechResult.RecognizedText))
        {
            return Ok(new SpeechPriceResponse(
                speechResult.RecognizedText ?? string.Empty,
                false,
                null,
                speechResult.Error ?? "Couldn't understand the price. Please try again."));
        }

        try
        {
            var update = new ImageMetadataUpdate(RawPriceText: speechResult.RecognizedText);
            var image = await jobManager.UpdateImageMetadataAsync(jobId, imageId, update, cancellationToken);
            return Ok(new SpeechPriceResponse(speechResult.RecognizedText, true, ImageResponse.From(image), null));
        }
        catch (ValidationException ex)
        {
            // Ambiguous price text — same non-error treatment as a low-confidence transcript.
            return Ok(new SpeechPriceResponse(speechResult.RecognizedText, false, null, ex.Message));
        }
    }
}
