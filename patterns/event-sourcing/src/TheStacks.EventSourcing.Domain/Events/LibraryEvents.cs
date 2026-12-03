namespace TheStacks.EventSourcing.Domain.Events;

/// <summary>
/// Everything the event store can hold. The concrete type is serialized with a
/// stable <c>$type</c> discriminator; it is never inferred from an assembly name.
/// Book and member events seed the catalogue; loan events are the lending stream.
/// </summary>
public abstract record LibraryEvent;

public sealed record BookAdded(
    int BookId,
    string Title,
    string Author,
    string Isbn) : LibraryEvent;

public sealed record MemberRegistered(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt) : LibraryEvent;

public sealed record LoanBorrowed(
    int MemberId,
    int BookId,
    DateTime BorrowedAt,
    DateTime DueAt) : LibraryEvent;

public sealed record LoanReturned(
    DateTime ReturnedAt,
    int DaysLate,
    decimal FineAmount) : LibraryEvent;

public sealed record LoanFinePaid(
    DateTime PaidAt) : LibraryEvent;

public static class LibraryEventTypes
{
    public const string BookAdded = "BookAdded";
    public const string MemberRegistered = "MemberRegistered";
    public const string LoanBorrowed = "LoanBorrowed";
    public const string LoanReturned = "LoanReturned";
    public const string LoanFinePaid = "LoanFinePaid";
}
