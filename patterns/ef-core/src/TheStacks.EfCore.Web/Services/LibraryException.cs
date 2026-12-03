namespace TheStacks.EfCore.Web.Services;

/// <summary>
/// A rule violation (400) or a missing row (404) that the HTTP layer turns
/// into the contract's <c>{ "error": "..." }</c> body.
/// </summary>
public sealed class LibraryException : Exception
{
    public LibraryException(int statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public int StatusCode { get; }

    public static LibraryException Rule(string message) =>
        new(StatusCodes.Status400BadRequest, message);

    public static LibraryException NotFound(string message) =>
        new(StatusCodes.Status404NotFound, message);
}
