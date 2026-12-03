using Microsoft.Data.Sqlite;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// Creates the SQLite file, event log, projections and id allocator. The file is
/// never dropped: events survive restarts, and projections are rebuilt from them.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksEventSourcing";

    public const string DatabaseFileName = "StacksEventSourcing.db";

    public static string DefaultDatabasePath =>
        Path.Combine(AppContext.BaseDirectory, "data", DatabaseFileName);

    public static string BuildConnectionString(string dataSource) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = dataSource,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true,
            DefaultTimeout = 30,
            Pooling = true
        }.ConnectionString;

    public static async Task<string> InitializeAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);

        if (string.IsNullOrWhiteSpace(builder.DataSource))
        {
            throw new InvalidOperationException("The SQLite connection string must specify a data source.");
        }

        var fullPath = Path.GetFullPath(builder.DataSource);
        var directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        builder.DataSource = fullPath;
        builder.Mode = SqliteOpenMode.ReadWriteCreate;
        builder.ForeignKeys = true;
        builder.DefaultTimeout = builder.DefaultTimeout > 0 ? builder.DefaultTimeout : 30;
        builder.Pooling = true;

        var normalized = builder.ConnectionString;

        await using var connection = new SqliteConnection(normalized);
        await connection.OpenAsync(cancellationToken);

        await using var schema = connection.CreateCommand();
        schema.CommandText = SchemaSql;
        schema.CommandTimeout = 120;
        await schema.ExecuteNonQueryAsync(cancellationToken);

        return normalized;
    }

    private const string SchemaSql = """
        PRAGMA journal_mode = WAL;
        PRAGMA foreign_keys = ON;

        -- The system of record. GlobalPosition gives projections a replay order.
        CREATE TABLE IF NOT EXISTS Events
        (
            GlobalPosition INTEGER PRIMARY KEY AUTOINCREMENT,
            StreamId       TEXT NOT NULL,
            StreamVersion  INTEGER NOT NULL,
            EventType      TEXT NOT NULL,
            Payload        TEXT NOT NULL,
            OccurredAt     TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
            CONSTRAINT CK_Events_StreamVersion CHECK (StreamVersion > 0)
        );

        CREATE UNIQUE INDEX IF NOT EXISTS UX_Events_StreamVersion
            ON Events(StreamId, StreamVersion);

        -- Allocate ids with INTEGER PRIMARY KEY + last_insert_rowid(). Loans start at 1;
        -- member/book allocations start above the seed ids so tests never collide.
        CREATE TABLE IF NOT EXISTS LoanIds
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT
        );

        CREATE TABLE IF NOT EXISTS MemberIds
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT
        );

        CREATE TABLE IF NOT EXISTS BookIds
        (
            Id INTEGER PRIMARY KEY AUTOINCREMENT
        );

        INSERT INTO sqlite_sequence(name, seq)
        SELECT 'MemberIds', 999
        WHERE NOT EXISTS
        (
            SELECT 1 FROM sqlite_sequence WHERE name = 'MemberIds'
        );

        INSERT INTO sqlite_sequence(name, seq)
        SELECT 'BookIds', 999
        WHERE NOT EXISTS
        (
            SELECT 1 FROM sqlite_sequence WHERE name = 'BookIds'
        );

        -- Disposable read models. Every row is projected from Events.
        CREATE TABLE IF NOT EXISTS Books
        (
            BookId      INTEGER PRIMARY KEY,
            Title       TEXT NOT NULL,
            Author      TEXT NOT NULL,
            Isbn        TEXT NOT NULL UNIQUE,
            IsAvailable INTEGER NOT NULL CHECK (IsAvailable IN (0, 1))
        );

        CREATE TABLE IF NOT EXISTS Members
        (
            MemberId INTEGER PRIMARY KEY,
            FullName TEXT NOT NULL,
            Email    TEXT NOT NULL UNIQUE,
            IsActive INTEGER NOT NULL CHECK (IsActive IN (0, 1)),
            JoinedAt TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS Loans
        (
            LoanId     INTEGER PRIMARY KEY,
            MemberId   INTEGER NOT NULL REFERENCES Members(MemberId),
            BookId     INTEGER NOT NULL REFERENCES Books(BookId),
            BorrowedAt TEXT NOT NULL,
            DueAt      TEXT NOT NULL,
            ReturnedAt TEXT NULL,
            DaysLate   INTEGER NOT NULL DEFAULT 0,
            FineAmount TEXT NOT NULL DEFAULT '0.00',
            FinePaid   INTEGER NOT NULL DEFAULT 0 CHECK (FinePaid IN (0, 1)),
            CHECK (DueAt > BorrowedAt)
        );

        -- At most one active loan per book. Partial unique indexes are SQLite-native.
        CREATE UNIQUE INDEX IF NOT EXISTS UX_Loans_ActiveBook
            ON Loans(BookId)
            WHERE ReturnedAt IS NULL;

        CREATE INDEX IF NOT EXISTS IX_Loans_Member
            ON Loans(MemberId);
        """;
}
