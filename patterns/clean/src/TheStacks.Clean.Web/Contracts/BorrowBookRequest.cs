namespace TheStacks.Clean.Web.Contracts;

/// <summary>
/// The HTTP request body. JSON binding is case-insensitive, so the documented
/// camelCase body binds to these PascalCase properties.
/// </summary>
public sealed record BorrowBookRequest(int MemberId, int BookId);
