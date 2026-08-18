using System.Security.Cryptography;
using System.Text;

namespace CollectionMediaProcessor.Api.Middleware;

/// <summary>
/// Requires a matching X-Api-Key header on every request except /api/health. Only enforced
/// when API_KEY is actually configured — local dev without it stays exactly as open as before,
/// matching the same presence-based switch used for GOOGLE_CLOUD_PROJECT elsewhere.
/// </summary>
public sealed class ApiKeyMiddleware(RequestDelegate next, ILogger<ApiKeyMiddleware> logger)
{
    private const string HeaderName = "X-Api-Key";

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        var configuredKey = configuration["API_KEY"];

        if (string.IsNullOrEmpty(configuredKey) || context.Request.Path.StartsWithSegments("/api/health"))
        {
            await next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue(HeaderName, out var providedKey) ||
            !KeysMatch(providedKey.ToString(), configuredKey))
        {
            logger.LogWarning("Rejected request to {Path} — missing or invalid {Header}", context.Request.Path, HeaderName);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { title = "Missing or invalid API key." });
            return;
        }

        await next(context);
    }

    // Constant-time comparison — avoids leaking key length/prefix via response timing.
    private static bool KeysMatch(string provided, string configured)
        => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(configured));
}
