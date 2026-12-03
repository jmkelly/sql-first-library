using System.Text.Json;
using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Web.Middleware;

/// <summary>
/// The one place HTTP status codes are chosen. Use cases and entities throw
/// domain-shaped exceptions; this adapter maps them to the contract's JSON.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (statusCode, message) = exception switch
            {
                NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Message),
                RuleViolationException violation => (StatusCodes.Status400BadRequest, violation.Message),
                BadHttpRequestException or JsonException =>
                    (StatusCodes.Status400BadRequest, "Invalid request body."),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.")
            };

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(
                    exception,
                    "Unhandled exception while processing {Method} {Path}.",
                    context.Request.Method,
                    context.Request.Path);
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            await context.Response.WriteAsJsonAsync(new { error = message });
        }
    }
}
