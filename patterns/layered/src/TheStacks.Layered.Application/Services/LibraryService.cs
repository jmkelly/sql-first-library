using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Application.Exceptions;
using TheStacks.Layered.Application.Models;
using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Application.Services;

/// <summary>
/// Owns the lending rules and the borrow/return/pay orchestration. Controllers
/// call this service; the service calls repository ports and a unit of work.
/// No EF Core or ASP.NET types appear in this project.
/// </summary>
public sealed class LibraryService : ILibraryService
{
    private readonly IBookRepository _books;
    private readonly IMemberRepository _members;
    private readonly ILoanRepository _loans;
    private readonly ILibrarySettingsRepository _settings;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public LibraryService(
        IBookRepository books,
        IMemberRepository members,
        ILoanRepository loans,
        ILibrarySettingsRepository settings,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _books = books;
        _members = members;
        _loans = loans;
        _settings = settings;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<BookDto>> GetBooksAsync(
        CancellationToken cancellationToken = default)
    {
        var books = await _books.GetAllAsync(cancellationToken);
        return books
            .Select(book => new BookDto(
                book.BookId,
                book.Title,
                book.Author,
                book.Isbn,
                book.IsAvailable))
            .ToList();
    }

    public async Task<IReadOnlyList<MemberDto>> GetMembersAsync(
        CancellationToken cancellationToken = default)
    {
        var members = await _members.GetAllAsync(cancellationToken);
        var loans = await _loans.GetAllAsync(null, cancellationToken);

        var stats = loans
            .GroupBy(loan => loan.MemberId)
            .ToDictionary(
                group => group.Key,
                group => new MemberStats(
                    group.Count(loan => loan.ReturnedAt is null),
                    group
                        .Where(loan => loan.ReturnedAt is not null && !loan.FinePaid)
                        .Sum(loan => loan.FineAmount)));

        return members
            .Select(member =>
            {
                stats.TryGetValue(member.MemberId, out var memberStats);

                return new MemberDto(
                    member.MemberId,
                    member.FullName,
                    member.Email,
                    member.IsActive,
                    AsUtc(member.JoinedAt),
                    memberStats.ActiveLoans,
                    memberStats.OutstandingFines);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<LoanDto>> GetLoansAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        var loans = await _loans.GetAllAsync(memberId, cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        return loans
            .Select(loan =>
            {
                var dueAt = AsUtc(loan.DueAt);

                return new LoanDto(
                    loan.LoanId,
                    loan.MemberId,
                    loan.Member?.FullName ?? string.Empty,
                    loan.BookId,
                    loan.Book?.Title ?? string.Empty,
                    AsUtc(loan.BorrowedAt),
                    dueAt,
                    loan.ReturnedAt is null ? null : AsUtc(loan.ReturnedAt.Value),
                    loan.FineAmount,
                    loan.FinePaid,
                    loan.ReturnedAt is null ? WholeDaysPast(dueAt, now) : 0);
            })
            .ToList();
    }

    public async Task<BorrowLoanResult> BorrowAsync(
        BorrowLoanRequest request,
        CancellationToken cancellationToken = default)
    {
        // The SQLite unit of work takes BEGIN IMMEDIATE before any checks, so
        // writers serialize. The filtered unique index on Loans(BookId) WHERE
        // ReturnedAt IS NULL is the final guarantee that one book cannot have
        // two active loans.
        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var settings = await _settings.GetAsync(cancellationToken);

            var member = await _members.GetForUpdateAsync(request.MemberId, cancellationToken)
                ?? throw new NotFoundException(LibraryMessages.MemberNotFound);

            if (!member.IsActive)
            {
                throw new BusinessRuleException(LibraryMessages.MemberInactive);
            }

            var book = await _books.GetForUpdateAsync(request.BookId, cancellationToken)
                ?? throw new NotFoundException(LibraryMessages.BookNotFound);

            if (!book.IsAvailable)
            {
                throw new BusinessRuleException(LibraryMessages.BookAlreadyOnLoan);
            }

            var activeLoans = await _loans.CountActiveForUpdateAsync(
                member.MemberId,
                cancellationToken);

            if (activeLoans >= settings.MaxActiveLoans)
            {
                throw new BusinessRuleException(LibraryMessages.LoanLimitReached);
            }

            var unpaidLoans = await _loans.GetUnpaidReturnedForUpdateAsync(
                member.MemberId,
                cancellationToken);

            if (unpaidLoans.Sum(loan => loan.FineAmount) > 0m)
            {
                throw new BusinessRuleException(LibraryMessages.MemberHasUnpaidFines);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var loan = new Loan
            {
                MemberId = member.MemberId,
                BookId = book.BookId,
                BorrowedAt = now,
                DueAt = now.AddDays(settings.LoanPeriodDays),
                FineAmount = 0m,
                FinePaid = false
            };

            await _loans.AddAsync(loan, cancellationToken);
            book.IsAvailable = false;

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new BorrowLoanResult(
                loan.LoanId,
                loan.MemberId,
                loan.BookId,
                AsUtc(loan.DueAt));
        }
        catch
        {
            await RollbackAsync(transaction);
            throw;
        }
    }

    public async Task<ReturnLoanResult> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var settings = await _settings.GetAsync(cancellationToken);

            var loan = await _loans.GetForUpdateAsync(loanId, cancellationToken)
                ?? throw new NotFoundException(LibraryMessages.LoanNotFound);

            if (loan.ReturnedAt is not null)
            {
                throw new BusinessRuleException(LibraryMessages.LoanAlreadyReturned);
            }

            var book = await _books.GetForUpdateAsync(loan.BookId, cancellationToken)
                ?? throw new NotFoundException(LibraryMessages.BookNotFound);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var daysLate = WholeDaysPast(AsUtc(loan.DueAt), now);
            var fineAmount = decimal.Round(
                daysLate * settings.DailyFineRate,
                2,
                MidpointRounding.AwayFromZero);

            loan.ReturnedAt = now;
            loan.FineAmount = fineAmount;
            loan.FinePaid = fineAmount == 0m;
            book.IsAvailable = true;

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new ReturnLoanResult(loan.LoanId, daysLate, fineAmount, now);
        }
        catch
        {
            await RollbackAsync(transaction);
            throw;
        }
    }

    public async Task<PayFinesResult> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var member = await _members.GetForUpdateAsync(memberId, cancellationToken)
                ?? throw new NotFoundException(LibraryMessages.MemberNotFound);

            var unpaidLoans = await _loans.GetUnpaidReturnedForUpdateAsync(
                member.MemberId,
                cancellationToken);

            var amountPaid = unpaidLoans.Sum(loan => loan.FineAmount);

            foreach (var loan in unpaidLoans)
            {
                loan.FinePaid = true;
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new PayFinesResult(member.MemberId, amountPaid);
        }
        catch
        {
            await RollbackAsync(transaction);
            throw;
        }
    }

    private static int WholeDaysPast(DateTime dueAt, DateTime now) =>
        now > dueAt ? (now - dueAt).Days : 0;

    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static async Task RollbackAsync(IUnitOfWorkTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch
        {
            // Disposal by the await using will finish the rollback. Keep the
            // original business or persistence exception instead of masking it.
        }
    }

    private readonly record struct MemberStats(int ActiveLoans, decimal OutstandingFines);
}
