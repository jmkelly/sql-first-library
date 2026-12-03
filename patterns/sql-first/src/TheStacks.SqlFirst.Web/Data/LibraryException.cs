namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// A rule violation or a missing record, already mapped to the HTTP status
/// the API should return.
/// </summary>
public sealed class LibraryException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
