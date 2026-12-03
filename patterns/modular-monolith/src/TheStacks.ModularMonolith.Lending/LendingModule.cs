using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TheStacks.ModularMonolith.Catalog;
using TheStacks.ModularMonolith.Membership;

namespace TheStacks.ModularMonolith.Lending;

internal sealed class LendingModule : ILendingModule
{
    private readonly LendingDbContext _db;
    private readonly ICatalogModule _catalog;
    private readonly IMembershipModule _membership;
    private readonly ILogger<LendingModule> _logger;

    public LendingModule(
        LendingDbContext db,
        ICatalogModule catalog,
        IMembershipModule membership,
        ILogger<LendingModule> logger)
    {
        _db = db;
        _catalog = catalog;
        _membership = membership;
        _logger = logger;
    }

    public async Task<IReadOnlyList<LoanInfo>> GetLoansAsync(
        int? memberId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Loan> query = _db.Loans.AsNoTracking();

        if (memberId is not null)
        {
            query = query.Where(x => x.MemberId == memberId.Value);
        }

        var loans = await query
            .OrderByDescending(x => x.BorrowedAt)
            .ThenByDescending(x => x.LoanId)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;

        return loans
            .Select(loan => new LoanInfo(
                loan.LoanId,
                loan.MemberId,
                loan.BookId,
                AsUtc(loan.BorrowedAt),
                AsUtc(loan.DueAt),
                loan.ReturnedAt is null ? null : AsUtc(loan.ReturnedAt.Value),
                loan.FineAmount,
                loan.FinePaid,
                DaysOverdue(loan, now)))
            .ToArray();
    }

    public async Task<IReadOnlyDictionary<int, MemberLoanSummary>> GetMemberSummariesAsync(
        IReadOnlyCollection<int> memberIds,
        CancellationToken cancellationToken = default)
    {
        var ids = memberIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<int, MemberLoanSummary>();
        }

        // SQLite has no native decimal type, so aggregate fines in memory
        // rather than asking the provider to SUM a decimal column.
        var rows = await _db.Loans
            .AsNoTracking()
            .Where(x => ids.Contains(x.MemberId))
            .Select(x => new
            {
                x.MemberId,
                IsActive = x.ReturnedAt == null,
                x.FinePaid,
                x.FineAmount
            })
            .ToListAsync(cancellationToken);

        return ids.ToDictionary(
            id => id,
            id =>
            {
                var memberLoans = rows.Where(row => row.MemberId == id).ToArray();
                return new MemberLoanSummary(
                    memberLoans.Count(row => row.IsActive),
                    memberLoans
                        .Where(row => !row.IsActive && !row.FinePaid)
                        .Sum(row => row.FineAmount));
            });
    }

    public async Task<BorrowOutcome> BorrowAsync(
        int memberId,
        int bookId,
        CancellationToken cancellationToken = default)
    {
        // Eligibility crosses module contracts. Lending never reads the
        // membership or catalogue tables itself.
        var member = await _membership.GetMemberAsync(memberId, cancellationToken);
        if (member is null)
        {
            return BorrowOutcome.Failed(BorrowStatus.MemberNotFound);
        }

        if (!member.IsActive)
        {
            return BorrowOutcome.Failed(BorrowStatus.MemberInactive);
        }

        var book = await _catalog.GetBookAsync(bookId, cancellationToken);
        if (book is null)
        {
            return BorrowOutcome.Failed(BorrowStatus.BookNotFound);
        }

        if (!book.IsAvailable)
        {
            return BorrowOutcome.Failed(BorrowStatus.BookAlreadyOnLoan);
        }

        // The catalogue reservation is a conditional UPDATE and commits before
        // this module opens its write transaction. That keeps the SQLite write
        // lock entirely inside Lending.
        var reservation = await _catalog.ReserveBookAsync(bookId, cancellationToken);
        if (reservation.Status == BookReservationStatus.NotFound)
        {
            return BorrowOutcome.Failed(BorrowStatus.BookNotFound);
        }

        if (reservation.Status == BookReservationStatus.Unavailable)
        {
            return BorrowOutcome.Failed(BorrowStatus.BookAlreadyOnLoan);
        }

        SqliteTransaction? transaction = null;

        try
        {
            transaction = await BeginImmediateAsync(cancellationToken);

            var settings = await SettingsAsync(cancellationToken);

            var activeLoans = await _db.Loans.CountAsync(
                x => x.MemberId == memberId && x.ReturnedAt == null,
                cancellationToken);

            if (activeLoans >= settings.MaxActiveLoans)
            {
                await transaction.RollbackAsync(cancellationToken);
                await ReleaseAfterFailureAsync(bookId);
                return BorrowOutcome.Failed(BorrowStatus.LoanLimitReached);
            }

            var outstandingFines = await OutstandingFinesAsync(memberId, cancellationToken);
            if (outstandingFines > 0m)
            {
                await transaction.RollbackAsync(cancellationToken);
                await ReleaseAfterFailureAsync(bookId);
                return BorrowOutcome.Failed(BorrowStatus.UnpaidFines);
            }

            var now = DateTime.UtcNow;
            var loan = Loan.Create(
                memberId,
                bookId,
                now,
                now.AddDays(settings.LoanPeriodDays));

            _db.Loans.Add(loan);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new BorrowOutcome(
                BorrowStatus.Borrowed,
                loan.LoanId,
                AsUtc(loan.DueAt));
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            if (transaction is not null)
            {
                await SafeRollbackAsync(transaction);
            }

            await ReleaseAfterFailureAsync(bookId);
            return BorrowOutcome.Failed(BorrowStatus.BookAlreadyOnLoan);
        }
        catch
        {
            if (transaction is not null)
            {
                await SafeRollbackAsync(transaction);
            }

            await ReleaseAfterFailureAsync(bookId);
            throw;
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public async Task<ReturnOutcome> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        var loan = await _db.Loans.SingleOrDefaultAsync(
            x => x.LoanId == loanId,
            cancellationToken);

        if (loan is null)
        {
            return ReturnOutcome.Failed(ReturnStatus.LoanNotFound, loanId);
        }

        if (loan.ReturnedAt is not null)
        {
            return ReturnOutcome.Failed(ReturnStatus.AlreadyReturned, loanId);
        }

        var settings = await SettingsAsync(cancellationToken);
        var daysLate = loan.Return(DateTime.UtcNow, settings.DailyFineRate);

        await _db.SaveChangesAsync(cancellationToken);

        // The loan is committed before the book is released. A release
        // failure is logged rather than turning a successful return into a
        // 500 for the caller.
        try
        {
            await _catalog.ReleaseBookAsync(loan.BookId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Loan {LoanId} was returned but book {BookId} could not be released.",
                loan.LoanId,
                loan.BookId);
        }

        return new ReturnOutcome(
            ReturnStatus.Returned,
            loan.LoanId,
            daysLate,
            loan.FineAmount,
            AsUtc(loan.ReturnedAt!.Value));
    }

    public async Task<PayFinesOutcome> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        var member = await _membership.GetMemberAsync(memberId, cancellationToken);
        if (member is null)
        {
            return PayFinesOutcome.Failed(PayFinesStatus.MemberNotFound, memberId);
        }

        var unpaidLoans = await _db.Loans
            .Where(x => x.MemberId == memberId && x.ReturnedAt != null && !x.FinePaid)
            .ToListAsync(cancellationToken);

        var amountPaid = unpaidLoans.Sum(x => x.FineAmount);

        foreach (var loan in unpaidLoans)
        {
            loan.MarkFinePaid();
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new PayFinesOutcome(PayFinesStatus.Paid, memberId, amountPaid);
    }

    /// <summary>
    /// Opens the context's SQLite connection and starts BEGIN IMMEDIATE.
    /// Acquiring the write lock up front serialises concurrent borrows, so the
    /// active-loan count and the insert cannot interleave with another writer.
    /// </summary>
    private async Task<SqliteTransaction> BeginImmediateAsync(CancellationToken cancellationToken)
    {
        await _db.Database.OpenConnectionAsync(cancellationToken);

        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        var transaction = connection.BeginTransaction(deferred: false);
        _db.Database.UseTransaction(transaction);

        return transaction;
    }

    private async Task<LibrarySettings> SettingsAsync(CancellationToken cancellationToken) =>
        await _db.Settings
            .AsNoTracking()
            .SingleAsync(x => x.SettingId == 1, cancellationToken);

    private async Task<decimal> OutstandingFinesAsync(
        int memberId,
        CancellationToken cancellationToken)
    {
        var amounts = await _db.Loans
            .AsNoTracking()
            .Where(x => x.MemberId == memberId && x.ReturnedAt != null && !x.FinePaid)
            .Select(x => x.FineAmount)
            .ToListAsync(cancellationToken);

        return amounts.Sum();
    }

    private async Task ReleaseAfterFailureAsync(int bookId)
    {
        try
        {
            await _catalog.ReleaseBookAsync(bookId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Book {BookId} could not be released after a failed borrow.",
                bookId);
        }
    }

    private static async Task SafeRollbackAsync(DbTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch
        {
            // The transaction may already have been rolled back or completed.
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteErrorCode: 19,
            SqliteExtendedErrorCode: 2067
        };

    private static int DaysOverdue(Loan loan, DateTime now)
    {
        if (loan.ReturnedAt is not null || now <= loan.DueAt)
        {
            return 0;
        }

        return Math.Max(0, (now.Date - loan.DueAt.Date).Days);
    }

    private static DateTime AsUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
