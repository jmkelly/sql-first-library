using Dapper;
using Microsoft.Data.Sqlite;

namespace TheStacks.Dapper.Web.Data;

/// <summary>
/// Creates the SQLite file, schema and seed rows once. DDL is idempotent;
/// startup never drops the database.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksDapper";
    public const string DatabaseFileName = "StacksDapper.db";

    public static async Task InitializeAsync(string connectionString, CancellationToken ct = default)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(ct);

        await connection.ExecuteAsync(new CommandDefinition(
            ConnectionPragmasSql,
            commandTimeout: 120,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            SchemaSql,
            commandTimeout: 120,
            cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            SeedSql,
            commandTimeout: 120,
            cancellationToken: ct));
    }

    // WAL lets readers continue while one writer holds BEGIN IMMEDIATE.
    // busy_timeout makes a second writer wait for the first instead of failing.
    private const string ConnectionPragmasSql = """
        PRAGMA journal_mode = WAL;
        PRAGMA foreign_keys = ON;
        PRAGMA busy_timeout = 5000;
        """;

    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS Members
        (
            MemberId INTEGER PRIMARY KEY AUTOINCREMENT,
            FullName TEXT NOT NULL,
            Email    TEXT NOT NULL UNIQUE,
            IsActive INTEGER NOT NULL DEFAULT 1,
            JoinedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        );

        CREATE TABLE IF NOT EXISTS Books
        (
            BookId      INTEGER PRIMARY KEY AUTOINCREMENT,
            Title       TEXT NOT NULL,
            Author      TEXT NOT NULL,
            Isbn        TEXT NOT NULL UNIQUE,
            IsAvailable INTEGER NOT NULL DEFAULT 1
        );

        CREATE TABLE IF NOT EXISTS LibrarySettings
        (
            SettingId      INTEGER NOT NULL PRIMARY KEY CHECK (SettingId = 1),
            LoanPeriodDays INTEGER NOT NULL CHECK (LoanPeriodDays > 0),
            MaxActiveLoans INTEGER NOT NULL CHECK (MaxActiveLoans > 0),
            DailyFineRate  NUMERIC NOT NULL CHECK (DailyFineRate >= 0)
        );

        CREATE TABLE IF NOT EXISTS Loans
        (
            LoanId     INTEGER PRIMARY KEY AUTOINCREMENT,
            MemberId   INTEGER NOT NULL REFERENCES Members(MemberId),
            BookId     INTEGER NOT NULL REFERENCES Books(BookId),
            BorrowedAt TEXT NOT NULL,
            DueAt      TEXT NOT NULL,
            ReturnedAt TEXT NULL,
            FineAmount NUMERIC NOT NULL DEFAULT 0 CHECK (FineAmount >= 0),
            FinePaid   INTEGER NOT NULL DEFAULT 0,
            CHECK (DueAt > BorrowedAt)
        );

        -- The database-level guarantee behind the service's BEGIN IMMEDIATE:
        -- one un-returned loan per book.
        CREATE UNIQUE INDEX IF NOT EXISTS UX_Loans_ActiveBook
            ON Loans(BookId) WHERE ReturnedAt IS NULL;

        CREATE INDEX IF NOT EXISTS IX_Loans_ActiveMember
            ON Loans(MemberId) WHERE ReturnedAt IS NULL;

        CREATE INDEX IF NOT EXISTS IX_Loans_Member
            ON Loans(MemberId, BorrowedAt DESC);
        """;

    // INSERT OR IGNORE keeps the seed idempotent across restarts; the unique
    // Email and Isbn constraints decide whether a row is already present.
    private const string SeedSql = """
        INSERT OR IGNORE INTO LibrarySettings (SettingId, LoanPeriodDays, MaxActiveLoans, DailyFineRate)
        VALUES (1, 14, 3, 0.50);

        INSERT OR IGNORE INTO Books (Title, Author, Isbn) VALUES
            ('The Pragmatic Programmer', 'Andrew Hunt & David Thomas', '978-0201616224'),
            ('Designing Data-Intensive Applications', 'Martin Kleppmann', '978-1449373320'),
            ('Clean Code', 'Robert C. Martin', '978-0132350884'),
            ('The Mythical Man-Month', 'Frederick P. Brooks Jr.', '978-0201835953'),
            ('Refactoring', 'Martin Fowler', '978-0134757599'),
            ('Working Effectively with Legacy Code', 'Michael C. Feathers', '978-0131177055'),
            ('Domain-Driven Design', 'Eric Evans', '978-0321125217'),
            ('SQL Server Query Tuning and Optimization', 'Benjamin Nevarez', '978-1803242620');

        INSERT OR IGNORE INTO Members (FullName, Email, IsActive) VALUES
            ('Ada Lovelace', 'ada@example.com', 1),
            ('Grace Hopper', 'grace@example.com', 1),
            ('Alan Turing', 'alan@example.com', 0);
        """;
}
