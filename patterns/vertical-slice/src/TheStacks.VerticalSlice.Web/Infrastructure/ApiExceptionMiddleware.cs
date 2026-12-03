using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace TheStacks.VerticalSlice.Web.Infrastructure;

/// <summary>
/// Keeps every error response in the shared contract shape:
/// <c>{ "error": "..." }</c> with the documented status code.
/// </summary>
public sealed class ApiExceptionMiddleware(
    RequestDelegate next,
    ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ApiException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.Message);
        }
        catch (BadHttpRequestException)
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Invalid request body.");
        }
        catch (JsonException)
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Invalid request body.");
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unhandled exception while processing {Method} {Path}.",
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.");
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new ErrorResponse(message));
    }

    public sealed record ErrorResponse(string error);
}
