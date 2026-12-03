using Microsoft.AspNetCore.Http;

namespace TheStacks.VerticalSlice.Web.Infrastructure;

/// <summary>
/// A known, contract-level failure raised by a feature slice. The middleware turns
/// it into the documented <c>{ "error": "..." }</c> response.
/// </summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }

    public static ApiException RuleViolation(string message) =>
        new(StatusCodes.Status400BadRequest, message);

    public static ApiException NotFound(string message) =>
        new(StatusCodes.Status404NotFound, message);
}
