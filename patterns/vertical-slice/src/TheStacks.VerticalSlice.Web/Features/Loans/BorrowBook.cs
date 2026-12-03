using Dapper;
using Microsoft.Data.Sqlite;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Loans;

/// <summary>
/// Borrow slice. This handler owns the whole transaction: BEGIN IMMEDIATE takes the
/// SQLite writer lock before any reads, then the handler checks the lending rules,
/// inserts the loan, and takes the book off the shelf. The filtered unique index is
/// the database-level safety net.
/// </summary>
public static class BorrowBook
{
    private const string SettingsSql = """
        SELECT LoanPeriodDays, MaxActiveLoans
        FROM LibrarySettings
        WHERE SettingId = 1;
        """;

    private const string MemberSql = """
        SELECT IsActive
        FROM Members
        WHERE MemberId = @MemberId;
        """;

    private const string BookSql = """
        SELECT IsAvailable
        FROM Books
        WHERE BookId = @BookId;
        """;

    private const string ActiveLoanCountSql = """
        SELECT COUNT(*)
        FROM Loans
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NULL;
        """;

    private const string UnpaidFinesSql = """
        SELECT CAST(COALESCE(SUM(FineAmount), 0) AS REAL)
        FROM Loans
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0;
        """;

    private const string InsertLoanSql = """
        INSERT INTO Loans (MemberId, BookId, BorrowedAt, DueAt)
        VALUES (
            @MemberId,
            @BookId,
            strftime('%Y-%m-%dT%H:%M:%fZ', 'now'),
            strftime('%Y-%m-%dT%H:%M:%fZ', 'now', '+' || @LoanPeriodDays || ' days'));
        SELECT last_insert_rowid();
        """;

    private const string InsertedDueAtSql = """
        SELECT DueAt
        FROM Loans
        WHERE LoanId = @LoanId;
        """;

    private const string MarkBookUnavailableSql = """
        UPDATE Books
        SET IsAvailable = 0
        WHERE BookId = @BookId;
        """;

    public static IEndpointRouteBuilder MapBorrowBook(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/loans", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        BorrowRequest request,
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(
            new CommandDefinition("BEGIN IMMEDIATE;", cancellationToken: cancellationToken));

        try
        {
            var settings = await connection.QuerySingleAsync<LibrarySettings>(
                new CommandDefinition(SettingsSql, cancellationToken: cancellationToken));

            var member = await connection.QuerySingleOrDefaultAsync<MemberRow>(
                new CommandDefinition(
                    MemberSql,
                    new { request.MemberId },
                    cancellationToken: cancellationToken));

            if (member is null)
            {
                throw ApiException.NotFound("Member not found.");
            }

            if (!member.IsActive)
            {
                throw ApiException.RuleViolation("Member is inactive.");
            }

            var book = await connection.QuerySingleOrDefaultAsync<BookRow>(
                new CommandDefinition(
                    BookSql,
                    new { request.BookId },
                    cancellationToken: cancellationToken));

            if (book is null)
            {
                throw ApiException.NotFound("Book not found.");
            }

            if (!book.IsAvailable)
            {
                throw ApiException.RuleViolation("Book is already on loan.");
            }

            var activeLoans = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    ActiveLoanCountSql,
                    new { request.MemberId },
                    cancellationToken: cancellationToken));

            if (activeLoans >= settings.MaxActiveLoans)
            {
                throw ApiException.RuleViolation(
                    "Member has reached the active loan limit.");
            }

            var outstandingFines = await connection.ExecuteScalarAsync<decimal>(
                new CommandDefinition(
                    UnpaidFinesSql,
                    new { request.MemberId },
                    cancellationToken: cancellationToken));

            if (outstandingFines > 0)
            {
                throw ApiException.RuleViolation("Member has unpaid fines.");
            }

            var loanId = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    InsertLoanSql,
                    new { request.MemberId, request.BookId, settings.LoanPeriodDays },
                    cancellationToken: cancellationToken));

            var dueAt = await connection.ExecuteScalarAsync<string>(
                new CommandDefinition(
                    InsertedDueAtSql,
                    new { LoanId = loanId },
                    cancellationToken: cancellationToken))
                ?? throw new InvalidOperationException("Inserted loan has no due date.");

            await connection.ExecuteAsync(
                new CommandDefinition(
                    MarkBookUnavailableSql,
                    new { request.BookId },
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition("COMMIT;", cancellationToken: cancellationToken));

            return Results.Created(
                $"/api/loans/{loanId}",
                new BorrowResponse(
                    checked((int)loanId),
                    request.MemberId,
                    request.BookId,
                    dueAt));
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            await RollbackAsync(connection);
            throw ApiException.RuleViolation("Book is already on loan.");
        }
        catch
        {
            await RollbackAsync(connection);
            throw;
        }
    }

    private static async Task RollbackAsync(SqliteConnection connection)
    {
        try
        {
            await connection.ExecuteAsync(
                new CommandDefinition("ROLLBACK;", cancellationToken: CancellationToken.None));
        }
        catch
        {
            // The transaction may already be completed; disposal is the final guard.
        }
    }

    public sealed record BorrowRequest(int MemberId, int BookId);

    public sealed record BorrowResponse(
        int LoanId,
        int MemberId,
        int BookId,
        string DueAt);

    private sealed class LibrarySettings
    {
        public int LoanPeriodDays { get; set; }

        public int MaxActiveLoans { get; set; }
    }

    private sealed class MemberRow
    {
        public bool IsActive { get; set; }
    }

    private sealed class BookRow
    {
        public bool IsAvailable { get; set; }
    }
}
