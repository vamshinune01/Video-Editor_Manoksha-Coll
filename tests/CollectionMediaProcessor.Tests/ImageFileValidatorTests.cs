using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Media;
using Microsoft.Extensions.Options;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class ImageFileValidatorTests
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // ISO-BMFF: 4-byte box size (arbitrary for sniffing purposes) + 'ftyp' + 4-byte major brand.
    private static readonly byte[] Mp4Bytes =
        [0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x69, 0x73, 0x6F, 0x6D];
    private static readonly byte[] HeicBytes =
        [0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x68, 0x65, 0x69, 0x63];
    private static readonly byte[] WebmBytes = [0x1A, 0x45, 0xDF, 0xA3, 0x01, 0x02, 0x03, 0x04];

    private readonly ImageFileValidator _validator =
        new(Options.Create(new MediaProcessingOptions { MaxImageSizeMb = 1, MaxVideoSizeMb = 2 }));

    [Fact]
    public void ValidateSize_WithinLimit_Succeeds()
    {
        var result = _validator.ValidateSize(500 * 1024, isVideo: false); // 500 KB, under the 1 MB limit
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateSize_ExceedsLimit_Fails()
    {
        var result = _validator.ValidateSize(2 * 1024 * 1024, isVideo: false); // 2 MB, over the 1 MB image limit
        Assert.False(result.IsValid);
        Assert.Contains("1 MB", result.Error);
    }

    [Fact]
    public void ValidateSize_Video_UsesTheLargerVideoLimit()
    {
        // Over the 1 MB image limit but under the 2 MB video limit configured above.
        var result = _validator.ValidateSize((long)(1.5 * 1024 * 1024), isVideo: true);
        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateSize_ZeroOrNegative_Fails(long contentLength)
    {
        var result = _validator.ValidateSize(contentLength, isVideo: false);
        Assert.False(result.IsValid);
        Assert.Equal("File is empty.", result.Error);
    }

    [Fact]
    public async Task ValidateContentAsync_Mp4MagicBytes_DetectedAsVideo()
    {
        await using var stream = new MemoryStream(Mp4Bytes);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.True(result.IsValid);
        Assert.True(result.IsVideo);
        Assert.Equal(".mp4", result.DetectedExtension);
    }

    [Fact]
    public async Task ValidateContentAsync_WebmMagicBytes_DetectedAsVideo()
    {
        await using var stream = new MemoryStream(WebmBytes);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.True(result.IsValid);
        Assert.True(result.IsVideo);
        Assert.Equal(".webm", result.DetectedExtension);
    }

    [Fact]
    public async Task ValidateContentAsync_HeicBrand_StillDetectedAsPhotoNotVideo()
    {
        // HEIC shares the same 'ftyp' container as MP4 — only the brand at offset 8
        // distinguishes them, so this specifically guards against that regressing.
        await using var stream = new MemoryStream(HeicBytes);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.True(result.IsValid);
        Assert.False(result.IsVideo);
        Assert.Equal(".heic", result.DetectedExtension);
    }

    [Fact]
    public async Task ValidateContentAsync_JpegMagicBytes_Succeeds()
    {
        await using var stream = new MemoryStream(JpegBytes);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.True(result.IsValid);
        Assert.Equal(".jpg", result.DetectedExtension);
    }

    [Fact]
    public async Task ValidateContentAsync_PngMagicBytes_Succeeds()
    {
        await using var stream = new MemoryStream(PngBytes);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.True(result.IsValid);
        Assert.Equal(".png", result.DetectedExtension);
    }

    [Fact]
    public async Task ValidateContentAsync_UnrecognizedBytes_Fails()
    {
        await using var stream = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);
        var result = await _validator.ValidateContentAsync(stream);
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ValidateContentAsync_RenamedTextFilePretendingToBeJpeg_Fails()
    {
        // A .txt file with a client-supplied .jpg extension must still be rejected —
        // detection is by magic bytes, never by file name (spec section 34).
        await using var stream = new MemoryStream("plain text content"u8.ToArray());
        var result = await _validator.ValidateContentAsync(stream);
        Assert.False(result.IsValid);
    }
}
