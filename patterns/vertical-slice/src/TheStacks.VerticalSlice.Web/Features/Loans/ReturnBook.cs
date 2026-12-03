using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Loans;

/// <summary>
/// Return slice. BEGIN IMMEDIATE serializes it with borrow and payment writes,
/// then it assesses the fine and releases the book.
/// </summary>
public static class ReturnBook
{
    private const string LoanSql = """
        SELECT DueAt, BookId, ReturnedAt
        FROM Loans
        WHERE LoanId = @LoanId;
        """;

    private const string FineRateSql = """
        SELECT CAST(DailyFineRate AS REAL)
        FROM LibrarySettings
        WHERE SettingId = 1;
        """;

    private const string UpdateLoanSql = """
        UPDATE Loans
        SET ReturnedAt = @ReturnedAt,
            FineAmount = @FineAmount,
            FinePaid = @FinePaid
        WHERE LoanId = @LoanId;
        """;

    private const string ReleaseBookSql = """
        UPDATE Books
        SET IsAvailable = 1
        WHERE BookId = @BookId;
        """;

    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static IEndpointRouteBuilder MapReturnBook(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/loans/{loanId:int}/return", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        int loanId,
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(
            new CommandDefinition("BEGIN IMMEDIATE;", cancellationToken: cancellationToken));

        try
        {
            var loan = await connection.QuerySingleOrDefaultAsync<LoanRow>(
                new CommandDefinition(
                    LoanSql,
                    new { LoanId = loanId },
                    cancellationToken: cancellationToken));

            if (loan is null)
            {
                throw ApiException.NotFound("Loan not found.");
            }

            if (loan.ReturnedAt is not null)
            {
                throw ApiException.RuleViolation("Loan has already been returned.");
            }

            var dailyFineRate = await connection.ExecuteScalarAsync<decimal>(
                new CommandDefinition(
                    FineRateSql,
                    cancellationToken: cancellationToken));

            var returnedAt = DateTime.UtcNow;
            var dueAt = DateTimeOffset.Parse(
                loan.DueAt,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal).UtcDateTime;

            var elapsed = returnedAt - dueAt;
            var daysLate = elapsed > TimeSpan.Zero ? (int)elapsed.TotalDays : 0;
            var fineAmount = daysLate * dailyFineRate;
            var finePaid = fineAmount == 0m;
            var returnedAtText = returnedAt.ToString(
                TimestampFormat,
                CultureInfo.InvariantCulture);

            await connection.ExecuteAsync(
                new CommandDefinition(
                    UpdateLoanSql,
                    new
                    {
                        LoanId = loanId,
                        ReturnedAt = returnedAtText,
                        FineAmount = fineAmount,
                        FinePaid = finePaid
                    },
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition(
                    ReleaseBookSql,
                    new { loan.BookId },
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition("COMMIT;", cancellationToken: cancellationToken));

            return Results.Ok(
                new ReturnResponse(loanId, daysLate, fineAmount, returnedAtText));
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

    public sealed record ReturnResponse(
        int LoanId,
        int DaysLate,
        decimal FineAmount,
        string ReturnedAt);

    private sealed class LoanRow
    {
        public string DueAt { get; set; } = string.Empty;

        public int BookId { get; set; }

        public string? ReturnedAt { get; set; }
    }
}
