using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Domain.ReadModels;

/// <summary>Read-side shapes used by the API. They are projections, not aggregates.</summary>
public sealed record BookView(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

public sealed record MemberView(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt,
    int ActiveLoans,
    decimal OutstandingFines);

public sealed record LoanView(
    int LoanId,
    int MemberId,
    string MemberName,
    int BookId,
    string BookTitle,
    DateTime BorrowedAt,
    DateTime DueAt,
    DateTime? ReturnedAt,
    decimal FineAmount,
    bool FinePaid,
    int DaysOverdue);

public sealed record BorrowingStanding(int ActiveLoans, Money OutstandingFines);

public interface ILibraryQueries
{
    Task<IReadOnlyList<BookView>> GetBooksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MemberView>> GetMembersAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LoanView>> GetLoansAsync(
        MemberId? memberId,
        CancellationToken cancellationToken = default);

    Task<BorrowingStanding> GetBorrowingStandingAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default);
}
