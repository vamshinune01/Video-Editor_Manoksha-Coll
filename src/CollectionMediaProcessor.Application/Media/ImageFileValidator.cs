using CollectionMediaProcessor.Application.Configuration;
using Microsoft.Extensions.Options;

namespace CollectionMediaProcessor.Application.Media;

public sealed record ImageValidationResult(bool IsValid, string? Error, string? DetectedExtension, bool IsVideo = false)
{
    public static ImageValidationResult Success(string extension, bool isVideo = false) => new(true, null, extension, isVideo);

    public static ImageValidationResult Failure(string error) => new(false, error, null);
}

/// <summary>
/// Validates uploaded images by declared size and by sniffing magic bytes — never trusts
/// the client-supplied file name or content-type header alone (spec section 34).
/// </summary>
public sealed class ImageFileValidator(IOptions<MediaProcessingOptions> options)
{
    // ISO-BMFF 'ftyp' major brands that mean HEIC/HEIF, as opposed to the MP4-family brands
    // that container format is otherwise used for. Anything under 'ftyp' not in this set is
    // treated as video (see DetectMediaType) — real-world camera clips use many vendor-specific
    // brands, so an allowlist for video itself would be forever incomplete.
    private static readonly HashSet<string> HeicBrands = new(StringComparer.Ordinal)
    {
        "heic", "heix", "heim", "heis", "hevc", "hevx", "hevm", "hevs", "mif1", "msf1",
    };

    public ImageValidationResult ValidateSize(long contentLength, bool isVideo)
    {
        if (contentLength <= 0)
        {
            return ImageValidationResult.Failure("File is empty.");
        }

        var maxMb = isVideo ? options.Value.MaxVideoSizeMb : options.Value.MaxImageSizeMb;
        var maxBytes = maxMb * 1024L * 1024L;
        if (contentLength > maxBytes)
        {
            return ImageValidationResult.Failure($"File exceeds the {maxMb} MB limit.");
        }

        return ImageValidationResult.Success(string.Empty, isVideo);
    }

    public async Task<ImageValidationResult> ValidateContentAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var buffer = new byte[16];
        var read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
        if (content.CanSeek)
        {
            content.Seek(0, SeekOrigin.Begin);
        }

        var (extension, isVideo) = DetectMediaType(buffer.AsSpan(0, read));
        return extension is null
            ? ImageValidationResult.Failure("Unsupported or unrecognized file format.")
            : ImageValidationResult.Success(extension, isVideo);
    }

    private static (string? Extension, bool IsVideo) DetectMediaType(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return (".jpg", false);
        }

        if (header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
        {
            return (".png", false);
        }

        if (header.Length >= 12
            && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
            && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P')
        {
            return (".webp", false);
        }

        // ISO-BMFF container ('ftyp' box at offset 4) covers both HEIC and MP4/MOV — the major
        // brand at offset 8 is what tells them apart.
        if (header.Length >= 12 && header[4] == (byte)'f' && header[5] == (byte)'t' && header[6] == (byte)'y' && header[7] == (byte)'p')
        {
            var brand = System.Text.Encoding.ASCII.GetString(header.Slice(8, 4));
            return HeicBrands.Contains(brand) ? (".heic", false) : (".mp4", true);
        }

        // WebM/Matroska (EBML header).
        if (header.Length >= 4 && header[0] == 0x1A && header[1] == 0x45 && header[2] == 0xDF && header[3] == 0xA3)
        {
            return (".webm", true);
        }

        return (null, false);
    }
}
