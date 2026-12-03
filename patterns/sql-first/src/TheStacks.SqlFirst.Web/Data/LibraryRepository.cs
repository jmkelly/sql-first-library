using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// The app tier's only data access. Reads come from SQLite JSON views; writes
/// execute small SQL commands whose triggers enforce the lending rules.
/// </summary>
public sealed partial class LibraryRepository
{
    private readonly string _connectionString;

    public LibraryRepository(DatabaseHost database)
        : this(database.ConnectionString)
    {
    }

    // Used by the integration-test fixture, which owns its own SQLite file.
    public LibraryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public Task<string> GetBooksAsync(CancellationToken ct = default) =>
        ExecuteJsonAsync("SELECT Json FROM vw_BooksJson;", "[]", ct);

    public Task<string> GetMembersAsync(CancellationToken ct = default) =>
        ExecuteJsonAsync("SELECT Json FROM vw_MembersJson;", "[]", ct);

    public Task<string> GetLoansAsync(int? memberId, CancellationToken ct = default) =>
        ExecuteJsonAsync(
            """
            SELECT COALESCE(json_group_array(json(Json)), '[]')
            FROM (
                SELECT Json
                FROM vw_Loans
                WHERE @MemberId IS NULL OR MemberId = @MemberId
                ORDER BY BorrowedAt DESC
            );
            """,
            "[]",
            ct,
            new SqliteParameter("@MemberId", (object?)memberId ?? DBNull.Value));

    public async Task<string> BorrowBookAsync(int memberId, int bookId, CancellationToken ct = default)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var now = DateTime.UtcNow.ToString("O");

            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = (SqliteTransaction)transaction;
                insert.CommandText = """
                    INSERT INTO Loans (MemberId, BookId, BorrowedAt, DueAt)
                    VALUES (
                        @MemberId,
                        @BookId,
                        @Now,
                        strftime(
                            '%Y-%m-%dT%H:%M:%fZ',
                            @Now,
                            '+' || (SELECT LoanPeriodDays FROM LibrarySettings WHERE SettingId = 1) || ' days'
                        )
                    );
                    """;
                insert.Parameters.AddWithValue("@MemberId", memberId);
                insert.Parameters.AddWithValue("@BookId", bookId);
                insert.Parameters.AddWithValue("@Now", now);
                await insert.ExecuteNonQueryAsync(ct);
            }

            await using var select = connection.CreateCommand();
            select.Transaction = (SqliteTransaction)transaction;
            select.CommandText = """
                SELECT json_object(
                    'LoanId', last_insert_rowid(),
                    'MemberId', @MemberId,
                    'BookId', @BookId,
                    'DueAt', (SELECT DueAt FROM Loans WHERE LoanId = last_insert_rowid())
                );
                """;
            select.Parameters.AddWithValue("@MemberId", memberId);
            select.Parameters.AddWithValue("@BookId", bookId);

            var result = (string?)await select.ExecuteScalarAsync(ct) ?? "{}";
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (SqliteException ex)
        {
            await transaction.RollbackAsync(ct);
            throw Translate(ex);
        }
    }

    public async Task<string> ReturnBookAsync(int loanId, CancellationToken ct = default)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            var now = DateTime.UtcNow.ToString("O");

            await using (var update = connection.CreateCommand())
            {
                update.Transaction = (SqliteTransaction)transaction;
                update.CommandText = "UPDATE Loans SET ReturnedAt = @Now WHERE LoanId = @LoanId;";
                update.Parameters.AddWithValue("@Now", now);
                update.Parameters.AddWithValue("@LoanId", loanId);
                await update.ExecuteNonQueryAsync(ct);
            }

            await using var select = connection.CreateCommand();
            select.Transaction = (SqliteTransaction)transaction;
            select.CommandText = """
                SELECT json_object(
                    'LoanId', LoanId,
                    'DaysLate', CASE
                        WHEN julianday(date(ReturnedAt)) > julianday(date(DueAt))
                        THEN CAST(julianday(date(ReturnedAt)) - julianday(date(DueAt)) AS INTEGER)
                        ELSE 0
                    END,
                    'FineAmount', FineAmount,
                    'ReturnedAt', ReturnedAt
                )
                FROM Loans
                WHERE LoanId = @LoanId;
                """;
            select.Parameters.AddWithValue("@LoanId", loanId);

            var result = await select.ExecuteScalarAsync(ct);
            if (result is not string json)
            {
                throw new LibraryException(404, "Loan not found.");
            }

            await transaction.CommitAsync(ct);
            return json;
        }
        catch (SqliteException ex)
        {
            await transaction.RollbackAsync(ct);
            throw Translate(ex);
        }
    }

    public async Task<string> PayMemberFinesAsync(int memberId, CancellationToken ct = default)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        try
        {
            await using (var exists = connection.CreateCommand())
            {
                exists.Transaction = (SqliteTransaction)transaction;
                exists.CommandText = "SELECT COUNT(*) FROM Members WHERE MemberId = @MemberId;";
                exists.Parameters.AddWithValue("@MemberId", memberId);
                var count = (long)(await exists.ExecuteScalarAsync(ct) ?? 0L);
                if (count == 0)
                {
                    throw new LibraryException(404, "Member not found.");
                }
            }

            decimal amount;

            await using (var total = connection.CreateCommand())
            {
                total.Transaction = (SqliteTransaction)transaction;
                total.CommandText = """
                    SELECT COALESCE(SUM(FineAmount), 0)
                    FROM Loans
                    WHERE MemberId = @MemberId
                      AND ReturnedAt IS NOT NULL
                      AND FinePaid = 0
                      AND FineAmount > 0;
                    """;
                total.Parameters.AddWithValue("@MemberId", memberId);
                amount = Convert.ToDecimal(await total.ExecuteScalarAsync(ct) ?? 0m);
            }

            await using (var update = connection.CreateCommand())
            {
                update.Transaction = (SqliteTransaction)transaction;
                update.CommandText = """
                    UPDATE Loans
                    SET FinePaid = 1
                    WHERE MemberId = @MemberId
                      AND ReturnedAt IS NOT NULL
                      AND FinePaid = 0
                      AND FineAmount > 0;
                    """;
                update.Parameters.AddWithValue("@MemberId", memberId);
                await update.ExecuteNonQueryAsync(ct);
            }

            await using var select = connection.CreateCommand();
            select.Transaction = (SqliteTransaction)transaction;
            select.CommandText = "SELECT json_object('MemberId', @MemberId, 'AmountPaid', CAST(@Amount AS REAL));";
            select.Parameters.AddWithValue("@MemberId", memberId);
            select.Parameters.AddWithValue("@Amount", amount);

            var result = (string?)await select.ExecuteScalarAsync(ct) ?? "{}";
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (SqliteException ex)
        {
            await transaction.RollbackAsync(ct);
            throw Translate(ex);
        }
    }

    private async Task<string> ExecuteJsonAsync(
        string commandText,
        string emptyResult,
        CancellationToken ct,
        params SqliteParameter[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        command.Parameters.AddRange(parameters);

        try
        {
            var result = await command.ExecuteScalarAsync(ct);
            return result as string ?? emptyResult;
        }
        catch (SqliteException ex)
        {
            throw Translate(ex);
        }
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        await pragma.ExecuteNonQueryAsync(ct);

        return connection;
    }

    private static LibraryException Translate(SqliteException ex)
    {
        var message = ExtractMessage(ex.Message);

        return message switch
        {
            "Member not found." or "Book not found." or "Loan not found."
                => new LibraryException(404, message),
            "Member is inactive."
                or "Book is already on loan."
                or "Member has reached the active loan limit."
                or "Member has unpaid fines."
                or "Loan has already been returned."
                => new LibraryException(400, message),
            _ => new LibraryException(500, "An unexpected error occurred.")
        };
    }

    private static string ExtractMessage(string message)
    {
        var match = MessagePattern().Match(message);
        return match.Success ? match.Groups[1].Value : message;
    }

    [GeneratedRegex(@"'([^']+)'")]
    private static partial Regex MessagePattern();
}
