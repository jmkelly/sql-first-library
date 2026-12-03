namespace TheStacks.Dapper.Web.Domain;

/// <summary>
/// A business-rule failure or a missing row. The HTTP layer turns the status
/// code and message into the contract's <c>{ "error": "..." }</c> body.
/// </summary>
public sealed class LibraryException : Exception
{
    public LibraryException(int statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }

    public static LibraryException NotFound(string message) =>
        new(StatusCodes.Status404NotFound, message);

    public static LibraryException RuleViolation(string message) =>
        new(StatusCodes.Status400BadRequest, message);
}
