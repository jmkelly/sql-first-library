using TheStacks.Layered.Application.Models;

namespace TheStacks.Layered.Application.Services;

/// <summary>
/// The application layer's use cases. Controllers depend on this interface,
/// never on repositories or EF Core directly.
/// </summary>
public interface ILibraryService
{
    Task<IReadOnlyList<BookDto>> GetBooksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MemberDto>> GetMembersAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LoanDto>> GetLoansAsync(
        int? memberId,
        CancellationToken cancellationToken = default);

    Task<BorrowLoanResult> BorrowAsync(
        BorrowLoanRequest request,
        CancellationToken cancellationToken = default);

    Task<ReturnLoanResult> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default);

    Task<PayFinesResult> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default);
}
