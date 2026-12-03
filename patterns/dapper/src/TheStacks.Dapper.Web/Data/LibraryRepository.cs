using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using TheStacks.Dapper.Web.Domain;

namespace TheStacks.Dapper.Web.Data;

/// <summary>
/// Every runtime query lives here as hand-written SQLite SQL. The repository
/// does not know the lending rules; the service composes these operations
/// inside a BEGIN IMMEDIATE transaction. SQLite serialises writers, and the
/// partial unique index UX_Loans_ActiveBook backs up the service checks.
/// </summary>
public sealed class LibraryRepository
{
    private readonly string _connectionString;

    public LibraryRepository(DatabaseHost database)
        : this(database.ConnectionString)
    {
    }

    // Used by the integration-test fixture, which owns its own database file.
    public LibraryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<SqliteConnection> OpenConnectionAsync(CancellationToken ct = default)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);

        // Foreign keys are per connection in SQLite. busy_timeout makes a
        // writer wait for the current BEGIN IMMEDIATE holder instead of
        // failing with SQLITE_BUSY.
        await connection.ExecuteAsync(new CommandDefinition(
            "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;",
            cancellationToken: ct));

        return connection;
    }

    public async Task<IReadOnlyList<Book>> GetBooksAsync(CancellationToken ct = default)
    {
        await using var connection = await OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<Book>(new CommandDefinition(BooksSql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<Member>> GetMembersAsync(CancellationToken ct = default)
    {
        await using var connection = await OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<Member>(new CommandDefinition(MembersSql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<LoanRow>> GetLoansAsync(int? memberId, CancellationToken ct = default)
    {
        await using var connection = await OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<LoanRow>(new CommandDefinition(
            LoansSql,
            new { MemberId = memberId },
            cancellationToken: ct));
        return rows.AsList();
    }

    public Task<LibrarySettings?> GetSettingsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken ct) =>
        connection.QuerySingleOrDefaultAsync<LibrarySettings>(new CommandDefinition(
            SettingsSql,
            transaction: transaction,
            cancellationToken: ct));

    public Task<MemberState?> GetMemberAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken ct) =>
        connection.QuerySingleOrDefaultAsync<MemberState>(new CommandDefinition(
            MemberSql,
            new { MemberId = memberId },
            transaction,
            cancellationToken: ct));

    public Task<BookState?> GetBookAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int bookId,
        CancellationToken ct) =>
        connection.QuerySingleOrDefaultAsync<BookState>(new CommandDefinition(
            BookSql,
            new { BookId = bookId },
            transaction,
            cancellationToken: ct));

    public Task<int> CountActiveLoansAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken ct) =>
        connection.ExecuteScalarAsync<int>(new CommandDefinition(
            ActiveLoanCountSql,
            new { MemberId = memberId },
            transaction,
            cancellationToken: ct));

    public Task<decimal> GetOutstandingFineBalanceAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken ct) =>
        connection.ExecuteScalarAsync<decimal>(new CommandDefinition(
            OutstandingFineBalanceSql,
            new { MemberId = memberId },
            transaction,
            cancellationToken: ct));

    public async Task<int> InsertLoanAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        int bookId,
        DateTime borrowedAt,
        DateTime dueAt,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            InsertLoanSql,
            new
            {
                MemberId = memberId,
                BookId = bookId,
                BorrowedAt = ToSqliteUtc(borrowedAt),
                DueAt = ToSqliteUtc(dueAt)
            },
            transaction,
            cancellationToken: ct));

        var loanId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(
            LastInsertRowIdSql,
            transaction: transaction,
            cancellationToken: ct));

        return checked((int)loanId);
    }

    public Task<int> SetBookAvailabilityAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int bookId,
        bool isAvailable,
        CancellationToken ct) =>
        connection.ExecuteAsync(new CommandDefinition(
            SetBookAvailabilitySql,
            new { BookId = bookId, IsAvailable = isAvailable },
            transaction,
            cancellationToken: ct));

    public Task<LoanState?> GetLoanAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int loanId,
        CancellationToken ct) =>
        connection.QuerySingleOrDefaultAsync<LoanState>(new CommandDefinition(
            LoanSql,
            new { LoanId = loanId },
            transaction,
            cancellationToken: ct));

    public Task<int> RecordReturnAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int loanId,
        DateTime returnedAt,
        decimal fineAmount,
        bool finePaid,
        CancellationToken ct) =>
        connection.ExecuteAsync(new CommandDefinition(
            RecordReturnSql,
            new
            {
                LoanId = loanId,
                ReturnedAt = ToSqliteUtc(returnedAt),
                FineAmount = fineAmount,
                FinePaid = finePaid
            },
            transaction,
            cancellationToken: ct));

    public async Task<bool> MemberExistsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken ct)
    {
        var id = await connection.ExecuteScalarAsync<long?>(new CommandDefinition(
            MemberExistsSql,
            new { MemberId = memberId },
            transaction,
            cancellationToken: ct));

        return id.HasValue;
    }

    public Task<int> MarkFinesPaidAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken ct) =>
        connection.ExecuteAsync(new CommandDefinition(
            MarkFinesPaidSql,
            new { MemberId = memberId },
            transaction,
            cancellationToken: ct));

    private static string ToSqliteUtc(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

        return utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
    }

    private const string BooksSql = """
        SELECT BookId, Title, Author, Isbn, IsAvailable
        FROM Books
        ORDER BY Title;
        """;

    private const string MembersSql = """
        SELECT
            m.MemberId,
            m.FullName,
            m.Email,
            m.IsActive,
            m.JoinedAt,
            (SELECT COUNT(*)
             FROM Loans AS l
             WHERE l.MemberId = m.MemberId
               AND l.ReturnedAt IS NULL) AS ActiveLoans,
            (SELECT COALESCE(SUM(l.FineAmount), 0)
             FROM Loans AS l
             WHERE l.MemberId = m.MemberId
               AND l.ReturnedAt IS NOT NULL
               AND l.FinePaid = 0) AS OutstandingFines
        FROM Members AS m
        ORDER BY m.FullName;
        """;

    private const string LoansSql = """
        SELECT
            l.LoanId,
            l.MemberId,
            m.FullName AS MemberName,
            l.BookId,
            b.Title AS BookTitle,
            l.BorrowedAt,
            l.DueAt,
            l.ReturnedAt,
            l.FineAmount,
            l.FinePaid
        FROM Loans AS l
        INNER JOIN Members AS m ON m.MemberId = l.MemberId
        INNER JOIN Books AS b ON b.BookId = l.BookId
        WHERE @MemberId IS NULL OR l.MemberId = @MemberId
        ORDER BY l.BorrowedAt DESC, l.LoanId DESC;
        """;

    private const string SettingsSql = """
        SELECT LoanPeriodDays, MaxActiveLoans, DailyFineRate
        FROM LibrarySettings
        WHERE SettingId = 1;
        """;

    private const string MemberSql = """
        SELECT MemberId, IsActive
        FROM Members
        WHERE MemberId = @MemberId;
        """;

    private const string BookSql = """
        SELECT BookId, IsAvailable
        FROM Books
        WHERE BookId = @BookId;
        """;

    private const string ActiveLoanCountSql = """
        SELECT COUNT(*)
        FROM Loans
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NULL;
        """;

    private const string OutstandingFineBalanceSql = """
        SELECT COALESCE(SUM(FineAmount), 0)
        FROM Loans
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0;
        """;

    private const string InsertLoanSql = """
        INSERT INTO Loans (MemberId, BookId, BorrowedAt, DueAt)
        VALUES (@MemberId, @BookId, @BorrowedAt, @DueAt);
        """;

    private const string LastInsertRowIdSql = "SELECT last_insert_rowid();";

    private const string SetBookAvailabilitySql = """
        UPDATE Books
        SET IsAvailable = @IsAvailable
        WHERE BookId = @BookId;
        """;

    private const string LoanSql = """
        SELECT LoanId, BookId, DueAt, ReturnedAt
        FROM Loans
        WHERE LoanId = @LoanId;
        """;

    private const string RecordReturnSql = """
        UPDATE Loans
        SET ReturnedAt = @ReturnedAt,
            FineAmount = @FineAmount,
            FinePaid = @FinePaid
        WHERE LoanId = @LoanId;
        """;

    private const string MemberExistsSql = """
        SELECT MemberId
        FROM Members
        WHERE MemberId = @MemberId;
        """;

    private const string MarkFinesPaidSql = """
        UPDATE Loans
        SET FinePaid = 1
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0;
        """;
}
