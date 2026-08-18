using CollectionMediaProcessor.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CollectionMediaProcessor.Api.Middleware;

/// <summary>
/// Converts unhandled exceptions into a user-friendly problem response.
/// Never exposes stack traces or internal exception details to the client (spec section 32/33).
/// </summary>
public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled exception processing {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        var (statusCode, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, exception.Message),
            ValidationException => (StatusCodes.Status400BadRequest, exception.Message),
            VideoProcessingException => (StatusCodes.Status500InternalServerError, "Video generation failed. Your images are still available in this batch."),
            ArgumentException => (StatusCodes.Status400BadRequest, "The request was invalid."),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "The request is not permitted."),
            FileNotFoundException => (StatusCodes.Status404NotFound, "The requested resource was not found."),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred. Please try again."),
        };

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Extensions =
            {
                ["traceId"] = httpContext.TraceIdentifier,
            },
        };

        if (environment.IsDevelopment())
        {
            problemDetails.Detail = exception.Message;
        }

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
