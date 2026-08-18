using CollectionMediaProcessor.Application.Configuration;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Application.Media;

public sealed record ImageValidationResult(bool IsValid, string? Error, string? DetectedExtension)
{
    public static ImageValidationResult Success(string extension) => new(true, null, extension);

    public static ImageValidationResult Failure(string error) => new(false, error, null);
}

/// <summary>
/// Validates uploaded images by declared size and by sniffing magic bytes — never trusts
/// the client-supplied file name or content-type header alone (spec section 34).
/// </summary>
public sealed class ImageFileValidator(IOptions<MediaProcessingOptions> options)
{
    public ImageValidationResult ValidateSize(long contentLength)
    {
        if (contentLength <= 0)
        {
            return ImageValidationResult.Failure("File is empty.");
        }

        var maxBytes = options.Value.MaxImageSizeMb * 1024L * 1024L;
        if (contentLength > maxBytes)
        {
            return ImageValidationResult.Failure($"File exceeds the {options.Value.MaxImageSizeMb} MB limit.");
        }

        return ImageValidationResult.Success(string.Empty);
    }

    public async Task<ImageValidationResult> ValidateContentAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var buffer = new byte[16];
        var read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
        if (content.CanSeek)
        {
            content.Seek(0, SeekOrigin.Begin);
        }

        var extension = DetectImageType(buffer.AsSpan(0, read));
        return extension is null
            ? ImageValidationResult.Failure("Unsupported or unrecognized image format.")
            : ImageValidationResult.Success(extension);
    }

    private static string? DetectImageType(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ".jpg";
        }

        if (header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
        {
            return ".png";
        }

        if (header.Length >= 12
            && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
            && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P')
        {
            return ".webp";
        }

        if (header.Length >= 8 && header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p')
        {
            return ".heic";
        }

        return null;
    }
}
