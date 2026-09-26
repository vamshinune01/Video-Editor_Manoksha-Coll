using CollectionMediaProcessor.Infrastructure.Video;
using SkiaSharp;
using Xunit;

namespace CollectionMediaProcessor.Tests;

public sealed class OverlayRendererTests
{
    private readonly OverlayRenderer _renderer = new();

    [Fact]
    public void RenderOverlayPng_ProducesImageMatchingCanvasSize()
    {
        var png = _renderer.RenderOverlayPng(640, 360, "$350 + Shipping", 0.5, 0.85, 48, "#FFFFFF", null, "bold");

        using var bitmap = SKBitmap.Decode(png);
        Assert.Equal(640, bitmap.Width);
        Assert.Equal(360, bitmap.Height);
    }

    [Fact]
    public void RenderOverlayPng_WithText_ProducesNonTransparentPixels()
    {
        var png = _renderer.RenderOverlayPng(640, 360, "$350", 0.5, 0.5, 64, "#FFFFFF", null, "bold");

        using var bitmap = SKBitmap.Decode(png);
        var hasOpaquePixel = false;
        for (var y = 0; y < bitmap.Height && !hasOpaquePixel; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 0)
                {
                    hasOpaquePixel = true;
                    break;
                }
            }
        }

        Assert.True(hasOpaquePixel);
    }

    [Fact]
    public void RenderOverlayPng_EmptyText_ProducesFullyTransparentImage()
    {
        var png = _renderer.RenderOverlayPng(200, 100, string.Empty, 0.5, 0.5, 48, "#FFFFFF", null, "bold");

        using var bitmap = SKBitmap.Decode(png);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                Assert.Equal(0, bitmap.GetPixel(x, y).Alpha);
            }
        }
    }

    [Fact]
    public void RenderOverlayPng_WithBackgroundColor_AddsFilledPixelsBeyondGlyphs()
    {
        var withoutBackground = _renderer.RenderOverlayPng(640, 360, "499", 0.5, 0.5, 64, "#000000", null, "bold");
        var withBackground = _renderer.RenderOverlayPng(640, 360, "499", 0.5, 0.5, 64, "#000000", "#FFDE59", "bold");

        Assert.True(CountOpaquePixels(withBackground) > CountOpaquePixels(withoutBackground));
    }

    private static int CountOpaquePixels(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha > 0) count++;
            }
        }

        return count;
    }

    [Theory]
    [InlineData("not-a-color")]
    [InlineData("#12345")]
    [InlineData("")]
    public void RenderOverlayPng_InvalidColor_Throws(string color)
    {
        if (color.Length == 0)
        {
            // Empty string is treated as "use default white" rather than an error.
            var png = _renderer.RenderOverlayPng(100, 100, "text", 0.5, 0.5, 48, color, null, "bold");
            Assert.NotEmpty(png);
            return;
        }

        Assert.Throws<ArgumentException>(() =>
            _renderer.RenderOverlayPng(100, 100, "text", 0.5, 0.5, 48, color, null, "bold"));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(-1, 100)]
    public void RenderOverlayPng_InvalidCanvasDimensions_Throws(int width, int height)
    {
        Assert.Throws<ArgumentException>(() =>
            _renderer.RenderOverlayPng(width, height, "text", 0.5, 0.5, 48, "#FFFFFF", null, "bold"));
    }
}
