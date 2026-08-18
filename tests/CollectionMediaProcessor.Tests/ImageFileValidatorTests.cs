using CollectionMediaProcessor.Application.Configuration;
using CollectionMediaProcessor.Application.Media;
using Microsoft.Extensions.Options;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class ImageFileValidatorTests
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly ImageFileValidator _validator =
        new(Options.Create(new MediaProcessingOptions { MaxImageSizeMb = 1 }));

    [Fact]
    public void ValidateSize_WithinLimit_Succeeds()
    {
        var result = _validator.ValidateSize(500 * 1024); // 500 KB, under the 1 MB limit
        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateSize_ExceedsLimit_Fails()
    {
        var result = _validator.ValidateSize(2 * 1024 * 1024); // 2 MB, over the 1 MB limit
        Assert.False(result.IsValid);
        Assert.Contains("1 MB", result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidateSize_ZeroOrNegative_Fails(long contentLength)
    {
        var result = _validator.ValidateSize(contentLength);
        Assert.False(result.IsValid);
        Assert.Equal("File is empty.", result.Error);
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
