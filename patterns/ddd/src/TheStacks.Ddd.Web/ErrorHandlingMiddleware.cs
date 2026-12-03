using System.Text.Json;
using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Web;

/// <summary>
/// The single place where domain failures become HTTP. Rule violations are
/// 400, missing aggregates are 404, and malformed bodies are 400.
/// </summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DomainException exception) when (!context.Response.HasStarted)
        {
            var status = exception.Kind == DomainErrorKind.NotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            await WriteErrorAsync(context, status, exception.Message);
        }
        catch (BadHttpRequestException) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "Invalid request body.");
        }
        catch (JsonException) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "Invalid request body.");
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            logger.LogError(exception, "Unhandled exception while processing {Path}.", context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.");
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { error = message });
    }
}
