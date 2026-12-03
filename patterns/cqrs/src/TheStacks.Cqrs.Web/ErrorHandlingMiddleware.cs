using System.Text.Json;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Web;

/// <summary>
/// Keeps every failure in the contract's JSON envelope:
/// domain rule -> 400, missing entity -> 404, malformed JSON -> 400,
/// anything else -> 500. The exact strings are part of the contract.
/// </summary>
public sealed class ErrorHandlingMiddleware(
    RequestDelegate next,
    ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BadHttpRequestException) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "Invalid request body.");
        }
        catch (JsonException) when (!context.Response.HasStarted)
        {
            await WriteErrorAsync(context, StatusCodes.Status400BadRequest, "Invalid request body.");
        }
        catch (DomainException exception) when (!context.Response.HasStarted)
        {
            var status = exception is EntityNotFoundException
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            await WriteErrorAsync(context, status, exception.Message);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            logger.LogError(
                exception,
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
        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        await context.Response.WriteAsJsonAsync(
            new { error = message },
            cancellationToken: context.RequestAborted);
    }
}
