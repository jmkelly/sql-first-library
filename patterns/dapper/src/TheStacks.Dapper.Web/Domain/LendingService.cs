using Microsoft.Data.Sqlite;
using TheStacks.Dapper.Web.Contracts;
using TheStacks.Dapper.Web.Data;

namespace TheStacks.Dapper.Web.Domain;

/// <summary>
/// The transaction script. It owns the lending rules, the clock, due dates,
/// the loan limit and the fine arithmetic; the repository owns the SQL.
/// Each write runs in a SQLite BEGIN IMMEDIATE transaction, so writers
/// serialise before any rule is evaluated.
/// </summary>
public sealed class LendingService
{
    private readonly LibraryRepository _repository;

    public LendingService(LibraryRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<Book>> GetBooksAsync(CancellationToken ct = default) =>
        _repository.GetBooksAsync(ct);

    public Task<IReadOnlyList<Member>> GetMembersAsync(CancellationToken ct = default) =>
        _repository.GetMembersAsync(ct);

    public async Task<IReadOnlyList<Loan>> GetLoansAsync(int? memberId, CancellationToken ct = default)
    {
        var rows = await _repository.GetLoansAsync(memberId, ct);
        var now = DateTime.UtcNow;

        return rows.Select(row => new Loan(
            row.LoanId,
            row.MemberId,
            row.MemberName,
            row.BookId,
            row.BookTitle,
            AsUtc(row.BorrowedAt),
            AsUtc(row.DueAt),
            row.ReturnedAt is null ? null : AsUtc(row.ReturnedAt.Value),
            row.FineAmount,
            row.FinePaid,
            row.ReturnedAt is null ? WholeDaysPast(now, row.DueAt) : 0)).ToList();
    }

    public Task<BorrowResult> BorrowAsync(BorrowRequest request, CancellationToken ct = default) =>
        ExecuteInTransactionAsync(async (connection, transaction, token) =>
        {
            var settings = await _repository.GetSettingsAsync(connection, transaction, token)
                ?? throw new InvalidOperationException("Library settings are missing.");

            var member = await _repository.GetMemberAsync(connection, transaction, request.MemberId, token)
                ?? throw LibraryException.NotFound("Member not found.");

            if (!member.IsActive)
            {
                throw LibraryException.RuleViolation("Member is inactive.");
            }

            var book = await _repository.GetBookAsync(connection, transaction, request.BookId, token)
                ?? throw LibraryException.NotFound("Book not found.");

            if (!book.IsAvailable)
            {
                throw LibraryException.RuleViolation("Book is already on loan.");
            }

            var activeLoans = await _repository.CountActiveLoansAsync(
                connection, transaction, request.MemberId, token);

            if (activeLoans >= settings.MaxActiveLoans)
            {
                throw LibraryException.RuleViolation("Member has reached the active loan limit.");
            }

            var outstandingFines = await _repository.GetOutstandingFineBalanceAsync(
                connection, transaction, request.MemberId, token);

            if (outstandingFines > 0m)
            {
                throw LibraryException.RuleViolation("Member has unpaid fines.");
            }

            var borrowedAt = DateTime.UtcNow;
            var dueAt = borrowedAt.AddDays(settings.LoanPeriodDays);

            int loanId;
            try
            {
                loanId = await _repository.InsertLoanAsync(
                    connection, transaction, request.MemberId, request.BookId, borrowedAt, dueAt, token);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                // The partial unique index UX_Loans_ActiveBook is the last
                // line of defence if a writer ever bypasses the service.
                throw LibraryException.RuleViolation("Book is already on loan.");
            }

            await _repository.SetBookAvailabilityAsync(
                connection, transaction, request.BookId, isAvailable: false, token);

            return new BorrowResult(loanId, request.MemberId, request.BookId, dueAt);
        }, ct);

    public Task<ReturnResult> ReturnAsync(int loanId, CancellationToken ct = default) =>
        ExecuteInTransactionAsync(async (connection, transaction, token) =>
        {
            var loan = await _repository.GetLoanAsync(connection, transaction, loanId, token)
                ?? throw LibraryException.NotFound("Loan not found.");

            if (loan.ReturnedAt is not null)
            {
                throw LibraryException.RuleViolation("Loan has already been returned.");
            }

            var settings = await _repository.GetSettingsAsync(connection, transaction, token)
                ?? throw new InvalidOperationException("Library settings are missing.");

            var returnedAt = DateTime.UtcNow;
            var daysLate = WholeDaysPast(returnedAt, loan.DueAt);
            var fineAmount = daysLate * settings.DailyFineRate;
            var finePaid = fineAmount == 0m;

            await _repository.RecordReturnAsync(
                connection, transaction, loan.LoanId, returnedAt, fineAmount, finePaid, token);

            await _repository.SetBookAvailabilityAsync(
                connection, transaction, loan.BookId, isAvailable: true, token);

            return new ReturnResult(loan.LoanId, daysLate, fineAmount, returnedAt);
        }, ct);

    public Task<PayFinesResult> PayFinesAsync(int memberId, CancellationToken ct = default) =>
        ExecuteInTransactionAsync(async (connection, transaction, token) =>
        {
            var exists = await _repository.MemberExistsAsync(
                connection, transaction, memberId, token);

            if (!exists)
            {
                throw LibraryException.NotFound("Member not found.");
            }

            var amountPaid = await _repository.GetOutstandingFineBalanceAsync(
                connection, transaction, memberId, token);

            await _repository.MarkFinesPaidAsync(connection, transaction, memberId, token);

            return new PayFinesResult(memberId, amountPaid);
        }, ct);

    /// <summary>
    /// Whole UTC day boundaries past the due date, matching SQL-first's
    /// DATEDIFF(day, DueAt, now) behaviour.
    /// </summary>
    private static int WholeDaysPast(DateTime now, DateTime dueAt)
    {
        dueAt = AsUtc(dueAt);
        return now > dueAt ? (now.Date - dueAt.Date).Days : 0;
    }

    private static DateTime AsUtc(DateTime value) =>
        value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private async Task<T> ExecuteInTransactionAsync<T>(
        Func<SqliteConnection, SqliteTransaction, CancellationToken, Task<T>> action,
        CancellationToken ct)
    {
        await using var connection = await _repository.OpenConnectionAsync(ct);

        // deferred: false is BEGIN IMMEDIATE: take the write lock up front so
        // eligibility checks and the insert see one consistent serialised view.
        using var transaction = connection.BeginTransaction(deferred: false);

        try
        {
            var result = await action(connection, transaction, ct);
            transaction.Commit();
            return result;
        }
        catch
        {
            try
            {
                transaction.Rollback();
            }
            catch (InvalidOperationException)
            {
                // The transaction already completed; keep the original failure.
            }

            throw;
        }
    }
}
