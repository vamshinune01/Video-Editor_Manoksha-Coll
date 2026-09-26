using System.Text.RegularExpressions;
using SkiaSharp;

namespace CollectionMediaProcessor.Infrastructure.Video;

/// <summary>
/// Renders the price-overlay text as a transparent PNG using SkiaSharp (MIT-licensed).
/// The PNG is later composited onto each image segment by FFmpeg's "overlay" filter — raw
/// text never becomes part of an FFmpeg command line or filter graph (spec section 35).
/// </summary>
public sealed partial class OverlayRenderer
{
    private const int MaxDisplayTextLength = 200;

    private static readonly string[] FontFallbacks =
        ["Arial", "Helvetica Neue", "Helvetica", "DejaVu Sans", "Liberation Sans", "Verdana", "Segoe UI"];

    public byte[] RenderOverlayPng(
        int canvasWidth,
        int canvasHeight,
        string? displayText,
        double positionX,
        double positionY,
        double fontSize,
        string textColorHex,
        string? backgroundColorHex,
        string fontWeight)
    {
        if (canvasWidth <= 0 || canvasHeight <= 0)
        {
            throw new ArgumentException("Canvas dimensions must be positive.");
        }

        var text = displayText ?? string.Empty;
        if (text.Length > MaxDisplayTextLength)
        {
            text = text[..MaxDisplayTextLength];
        }

        using var bitmap = new SKBitmap(canvasWidth, canvasHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);

        if (!string.IsNullOrWhiteSpace(text))
        {
            var clampedFontSize = (float)Math.Clamp(fontSize, 8, 400);
            var color = ParseColor(textColorHex);
            var isBold = string.Equals(fontWeight, "bold", StringComparison.OrdinalIgnoreCase);

            using var typeface = ResolveTypeface(isBold);
            using var font = new SKFont(typeface, clampedFontSize);
            using var paint = new SKPaint { Color = color, IsAntialias = true };

            font.MeasureText(text, out var bounds, paint);

            var anchorX = (float)Math.Clamp(positionX, 0, 1) * canvasWidth;
            var anchorY = (float)Math.Clamp(positionY, 0, 1) * canvasHeight;
            var drawX = anchorX - bounds.MidX;
            var drawY = anchorY - bounds.MidY;

            if (!string.IsNullOrWhiteSpace(backgroundColorHex))
            {
                // Price-tag backdrop, sized to the measured glyph bounds plus padding that
                // scales with font size so the tag looks proportional at any text size.
                var paddingX = clampedFontSize * 0.45f;
                var paddingY = clampedFontSize * 0.3f;
                var tagRect = new SKRect(
                    drawX + bounds.Left - paddingX,
                    drawY + bounds.Top - paddingY,
                    drawX + bounds.Right + paddingX,
                    drawY + bounds.Bottom + paddingY);
                using var backgroundPaint = new SKPaint { Color = ParseColor(backgroundColorHex), IsAntialias = true };
                var cornerRadius = clampedFontSize * 0.12f;
                canvas.DrawRoundRect(tagRect, cornerRadius, cornerRadius, backgroundPaint);
            }

            canvas.DrawText(text, drawX, drawY, SKTextAlign.Left, font, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKTypeface ResolveTypeface(bool bold)
    {
        var style = bold ? SKFontStyle.Bold : SKFontStyle.Normal;
        foreach (var name in FontFallbacks)
        {
            var typeface = SKFontManager.Default.MatchFamily(name, style);
            if (typeface is not null)
            {
                return typeface;
            }
        }

        return SKTypeface.Default;
    }

    private static SKColor ParseColor(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return SKColors.White;
        }

        var value = hex.Trim();
        if (!HexColorRegex().IsMatch(value))
        {
            throw new ArgumentException($"Invalid color value '{hex}'.");
        }

        if (!value.StartsWith('#'))
        {
            value = "#" + value;
        }

        return SKColor.Parse(value);
    }

    [GeneratedRegex("^#?([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorRegex();
}
