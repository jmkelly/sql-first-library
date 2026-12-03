using Microsoft.Data.Sqlite;

namespace TheStacks.VerticalSlice.Web.Infrastructure;

/// <summary>
/// Creates the SQLite database file and seed data idempotently. The bootstrap is
/// shared infrastructure; every runtime read and write lives inside a feature slice.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksVerticalSlice";

    public const string DatabaseFileName = DatabaseName + ".db";

    public static async Task InitializeAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var journal = connection.CreateCommand())
        {
            // WAL keeps readers running while a borrow transaction holds the writer lock.
            journal.CommandText = "PRAGMA journal_mode=WAL;";
            await journal.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var schema = connection.CreateCommand();
        schema.CommandText = SchemaSql;
        await schema.ExecuteNonQueryAsync(cancellationToken);
    }

    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS Members
        (
            MemberId INTEGER PRIMARY KEY AUTOINCREMENT,
            FullName TEXT    NOT NULL,
            Email    TEXT    NOT NULL UNIQUE,
            IsActive INTEGER NOT NULL DEFAULT 1,
            JoinedAt TEXT    NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
        );

        CREATE TABLE IF NOT EXISTS Books
        (
            BookId      INTEGER PRIMARY KEY AUTOINCREMENT,
            Title       TEXT    NOT NULL,
            Author      TEXT    NOT NULL,
            Isbn        TEXT    NOT NULL UNIQUE,
            IsAvailable INTEGER NOT NULL DEFAULT 1
        );

        CREATE TABLE IF NOT EXISTS LibrarySettings
        (
            SettingId      INTEGER PRIMARY KEY CHECK (SettingId = 1),
            LoanPeriodDays INTEGER NOT NULL CHECK (LoanPeriodDays > 0),
            MaxActiveLoans INTEGER NOT NULL CHECK (MaxActiveLoans > 0),
            DailyFineRate  NUMERIC NOT NULL CHECK (DailyFineRate >= 0)
        );

        CREATE TABLE IF NOT EXISTS Loans
        (
            LoanId     INTEGER PRIMARY KEY AUTOINCREMENT,
            MemberId   INTEGER NOT NULL REFERENCES Members(MemberId),
            BookId     INTEGER NOT NULL REFERENCES Books(BookId),
            BorrowedAt TEXT    NOT NULL,
            DueAt      TEXT    NOT NULL,
            ReturnedAt TEXT    NULL,
            FineAmount NUMERIC NOT NULL DEFAULT 0 CHECK (FineAmount >= 0),
            FinePaid   INTEGER NOT NULL DEFAULT 0,
            CHECK (DueAt > BorrowedAt)
        );

        -- The filtered unique index is the database's final guarantee that one book
        -- can never have two active loans, even if two requests race.
        CREATE UNIQUE INDEX IF NOT EXISTS UX_Loans_ActiveBook
            ON Loans(BookId)
            WHERE ReturnedAt IS NULL;

        CREATE INDEX IF NOT EXISTS IX_Loans_ActiveMember
            ON Loans(MemberId)
            WHERE ReturnedAt IS NULL;

        INSERT OR IGNORE INTO LibrarySettings
            (SettingId, LoanPeriodDays, MaxActiveLoans, DailyFineRate)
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
