using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheStacks.EfCore.Web.Contracts;
using TheStacks.EfCore.Web.Data;
using TheStacks.EfCore.Web.Models;

namespace TheStacks.EfCore.Web.Services;

/// <summary>
/// The small application service over the EF Core model. Reads use LINQ and
/// AsNoTracking; writes load tracked entities inside a transaction and apply
/// the lending rules before SaveChanges.
/// </summary>
public sealed class LibraryService
{
    private const string MemberNotFound = "Member not found.";
    private const string BookNotFound = "Book not found.";
    private const string LoanNotFound = "Loan not found.";

    private readonly LibraryDbContext _db;

    public LibraryService(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<BookResponse>> GetBooksAsync(
        CancellationToken cancellationToken = default)
    {
        return await _db.Books
            .AsNoTracking()
            .OrderBy(book => book.Title)
            .Select(book => new BookResponse
            {
                BookId = book.BookId,
                Title = book.Title,
                Author = book.Author,
                Isbn = book.Isbn,
                IsAvailable = book.IsAvailable
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MemberResponse>> GetMembersAsync(
        CancellationToken cancellationToken = default)
    {
        var members = await _db.Members
            .AsNoTracking()
            .OrderBy(member => member.FullName)
            .Select(member => new MemberResponse
            {
                MemberId = member.MemberId,
                FullName = member.FullName,
                Email = member.Email,
                IsActive = member.IsActive,
                JoinedAt = member.JoinedAt,
                ActiveLoans = member.Loans.Count(loan => loan.ReturnedAt == null),
                OutstandingFines = member.Loans
                    .Where(loan => loan.ReturnedAt != null && !loan.FinePaid)
                    .Sum(loan => (decimal?)loan.FineAmount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        foreach (var member in members)
        {
            member.JoinedAt = AsUtc(member.JoinedAt);
            member.OutstandingFines = Money(member.OutstandingFines);
        }

        return members;
    }

    public async Task<IReadOnlyList<LoanResponse>> GetLoansAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Loans.AsNoTracking();
        if (memberId is not null)
        {
            query = query.Where(loan => loan.MemberId == memberId);
        }

        var loans = await query
            .OrderByDescending(loan => loan.BorrowedAt)
            .Select(loan => new LoanResponse
            {
                LoanId = loan.LoanId,
                MemberId = loan.MemberId,
                MemberName = loan.Member.FullName,
                BookId = loan.BookId,
                BookTitle = loan.Book.Title,
                BorrowedAt = loan.BorrowedAt,
                DueAt = loan.DueAt,
                ReturnedAt = loan.ReturnedAt,
                FineAmount = loan.FineAmount,
                FinePaid = loan.FinePaid,
                DaysOverdue = 0
            })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var loan in loans)
        {
            loan.BorrowedAt = AsUtc(loan.BorrowedAt);
            loan.DueAt = AsUtc(loan.DueAt);
            loan.ReturnedAt = AsUtc(loan.ReturnedAt);
            loan.FineAmount = Money(loan.FineAmount);
            loan.DaysOverdue = loan.ReturnedAt is null
                ? WholeDaysPast(loan.DueAt, now)
                : 0;
        }

        return loans;
    }

    public async Task<BorrowResponse> BorrowAsync(
        int memberId,
        int bookId,
        CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync(cancellationToken);

        // BEGIN IMMEDIATE takes SQLite's write lock before the reads below, so
        // concurrent borrowers serialise instead of both seeing a free book.
        // The partial unique index is the final backstop.
        await using var transaction = await BeginImmediateTransactionAsync(cancellationToken);

        try
        {
            var member = await _db.Members
                .SingleOrDefaultAsync(
                    candidate => candidate.MemberId == memberId,
                    cancellationToken);

            if (member is null)
            {
                throw LibraryException.NotFound(MemberNotFound);
            }

            if (!member.IsActive)
            {
                throw LibraryException.Rule("Member is inactive.");
            }

            var book = await _db.Books
                .SingleOrDefaultAsync(
                    candidate => candidate.BookId == bookId,
                    cancellationToken);

            if (book is null)
            {
                throw LibraryException.NotFound(BookNotFound);
            }

            if (!book.IsAvailable)
            {
                throw LibraryException.Rule("Book is already on loan.");
            }

            var activeLoans = await _db.Loans.CountAsync(
                loan => loan.MemberId == memberId && loan.ReturnedAt == null,
                cancellationToken);

            if (activeLoans >= settings.MaxActiveLoans)
            {
                throw LibraryException.Rule("Member has reached the active loan limit.");
            }

            var hasUnpaidFines = await _db.Loans.AnyAsync(
                loan => loan.MemberId == memberId
                    && loan.ReturnedAt != null
                    && !loan.FinePaid
                    && loan.FineAmount > 0m,
                cancellationToken);

            if (hasUnpaidFines)
            {
                throw LibraryException.Rule("Member has unpaid fines.");
            }

            var now = DateTime.UtcNow;
            var dueAt = now.AddDays(settings.LoanPeriodDays);

            book.IsAvailable = false;
            var loan = new Loan
            {
                MemberId = memberId,
                BookId = bookId,
                BorrowedAt = now,
                DueAt = dueAt,
                ReturnedAt = null,
                FineAmount = 0m,
                FinePaid = false
            };
            _db.Loans.Add(loan);

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new BorrowResponse
            {
                LoanId = loan.LoanId,
                MemberId = memberId,
                BookId = bookId,
                DueAt = dueAt
            };
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw LibraryException.Rule("Book is already on loan.");
        }
    }

    public async Task<ReturnResponse> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        var settings = await GetSettingsAsync(cancellationToken);

        await using var transaction = await BeginImmediateTransactionAsync(cancellationToken);

        var loan = await _db.Loans
            .SingleOrDefaultAsync(
                candidate => candidate.LoanId == loanId,
                cancellationToken);

        if (loan is null)
        {
            throw LibraryException.NotFound(LoanNotFound);
        }

        if (loan.ReturnedAt is not null)
        {
            throw LibraryException.Rule("Loan has already been returned.");
        }

        var now = DateTime.UtcNow;
        var daysLate = WholeDaysPast(loan.DueAt, now);
        var fineAmount = daysLate * settings.DailyFineRate;

        loan.ReturnedAt = now;
        loan.FineAmount = fineAmount;
        loan.FinePaid = fineAmount == 0m;

        var book = await _db.Books.SingleAsync(
            candidate => candidate.BookId == loan.BookId,
            cancellationToken);
        book.IsAvailable = true;

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ReturnResponse
        {
            LoanId = loan.LoanId,
            DaysLate = daysLate,
            FineAmount = Money(fineAmount),
            ReturnedAt = now
        };
    }

    public async Task<PayFinesResponse> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await BeginImmediateTransactionAsync(cancellationToken);

        var member = await _db.Members
            .SingleOrDefaultAsync(
                candidate => candidate.MemberId == memberId,
                cancellationToken);

        if (member is null)
        {
            throw LibraryException.NotFound(MemberNotFound);
        }

        var unpaidLoans = await _db.Loans
            .Where(loan => loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .ToListAsync(cancellationToken);

        var amountPaid = unpaidLoans.Sum(loan => loan.FineAmount);
        foreach (var loan in unpaidLoans)
        {
            loan.FinePaid = true;
        }

        if (unpaidLoans.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new PayFinesResponse
        {
            MemberId = memberId,
            AmountPaid = Money(amountPaid)
        };
    }

    private async Task<LibrarySetting> GetSettingsAsync(CancellationToken cancellationToken)
    {
        return await _db.LibrarySettings
            .AsNoTracking()
            .SingleAsync(setting => setting.SettingId == 1, cancellationToken);
    }

    /// <summary>
    /// Opens the connection and starts SQLite's explicit BEGIN IMMEDIATE
    /// transaction. Microsoft.Data.Sqlite's deferred flag false issues the
    /// write lock up front; EF Core is then told to use that transaction.
    /// </summary>
    private async Task<SqliteTransaction> BeginImmediateTransactionAsync(
        CancellationToken cancellationToken)
    {
        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        var transaction = connection.BeginTransaction(deferred: false);
        await _db.Database.UseTransactionAsync(transaction, cancellationToken);
        return transaction;
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is SqliteException sqliteException
            && sqliteException.SqliteErrorCode == 19;
    }

    private static int WholeDaysPast(DateTime dueAtUtc, DateTime nowUtc)
    {
        var days = (nowUtc.Date - dueAtUtc.Date).Days;
        return days < 0 ? 0 : days;
    }

    // Add a two-decimal zero so JSON carries the contract's 0.00/2.50 shape.
    private static decimal Money(decimal value) => value + 0.00m;

    private static DateTime AsUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? AsUtc(DateTime? value) =>
        value is null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
}
