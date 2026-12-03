using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// Creates the demo database from SQL that is inlined in this file.
/// Every runtime read/write in the app goes through a stored procedure; this
/// bootstrap is the only place that issues DDL/DML directly.
/// </summary>
public static partial class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksSqlFirst";

    public static async Task InitializeAsync(string adminConnectionString, CancellationToken cancellationToken = default)
    {
        await using (var admin = new SqlConnection(adminConnectionString))
        {
            await admin.OpenAsync(cancellationToken);
            await using var create = admin.CreateCommand();
            create.CommandText = $"IF DB_ID(N'{DatabaseName}') IS NULL CREATE DATABASE [{DatabaseName}];";
            create.CommandTimeout = 120;
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        var builder = new SqlConnectionStringBuilder(adminConnectionString)
        {
            InitialCatalog = DatabaseName
        };

        await using var database = new SqlConnection(builder.ConnectionString);
        await database.OpenAsync(cancellationToken);
        await ExecuteScriptAsync(database, SchemaSql, cancellationToken);
    }

    private static async Task ExecuteScriptAsync(SqlConnection connection, string script, CancellationToken cancellationToken)
    {
        foreach (var batch in BatchSeparator().Split(script))
        {
            var sql = batch.Trim();
            if (sql.Length == 0)
            {
                continue;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BatchSeparator();

    // Schema, rules and seed data. Batches are separated with GO because
    // CREATE OR ALTER PROCEDURE / FUNCTION must be the first statement in a batch.
    private const string SchemaSql = """
        IF OBJECT_ID(N'dbo.Members', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Members
            (
                MemberId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Members PRIMARY KEY,
                FullName nvarchar(120) NOT NULL,
                Email    nvarchar(200) NOT NULL CONSTRAINT UQ_Members_Email UNIQUE,
                IsActive bit NOT NULL CONSTRAINT DF_Members_IsActive DEFAULT (1),
                JoinedAt datetime2(0) NOT NULL CONSTRAINT DF_Members_JoinedAt DEFAULT (SYSUTCDATETIME())
            );
        END;

        IF OBJECT_ID(N'dbo.Books', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Books
            (
                BookId      int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Books PRIMARY KEY,
                Title       nvarchar(200) NOT NULL,
                Author      nvarchar(120) NOT NULL,
                Isbn        nvarchar(20) NOT NULL CONSTRAINT UQ_Books_Isbn UNIQUE,
                IsAvailable bit NOT NULL CONSTRAINT DF_Books_IsAvailable DEFAULT (1)
            );
        END;

        IF OBJECT_ID(N'dbo.LibrarySettings', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.LibrarySettings
            (
                SettingId      tinyint NOT NULL CONSTRAINT PK_LibrarySettings PRIMARY KEY,
                LoanPeriodDays int NOT NULL CONSTRAINT CK_LibrarySettings_LoanPeriodDays CHECK (LoanPeriodDays > 0),
                MaxActiveLoans int NOT NULL CONSTRAINT CK_LibrarySettings_MaxActiveLoans CHECK (MaxActiveLoans > 0),
                DailyFineRate  decimal(6,2) NOT NULL CONSTRAINT CK_LibrarySettings_DailyFineRate CHECK (DailyFineRate >= 0),
                CONSTRAINT CK_LibrarySettings_SingleRow CHECK (SettingId = 1)
            );
        END;

        IF NOT EXISTS (SELECT 1 FROM dbo.LibrarySettings WHERE SettingId = 1)
        BEGIN
            INSERT dbo.LibrarySettings (SettingId, LoanPeriodDays, MaxActiveLoans, DailyFineRate)
            VALUES (1, 14, 3, 0.50);
        END;

        IF OBJECT_ID(N'dbo.Loans', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Loans
            (
                LoanId     int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Loans PRIMARY KEY,
                MemberId   int NOT NULL CONSTRAINT FK_Loans_Members REFERENCES dbo.Members(MemberId),
                BookId     int NOT NULL CONSTRAINT FK_Loans_Books REFERENCES dbo.Books(BookId),
                BorrowedAt datetime2(0) NOT NULL,
                DueAt      datetime2(0) NOT NULL,
                ReturnedAt datetime2(0) NULL,
                FineAmount decimal(8,2) NOT NULL CONSTRAINT DF_Loans_FineAmount DEFAULT (0),
                FinePaid   bit NOT NULL CONSTRAINT DF_Loans_FinePaid DEFAULT (0),
                CONSTRAINT CK_Loans_DueAfterBorrowed CHECK (DueAt > BorrowedAt),
                CONSTRAINT CK_Loans_FineAmount CHECK (FineAmount >= 0)
            );
        END;

        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Loans_ActiveBook' AND object_id = OBJECT_ID(N'dbo.Loans'))
        BEGIN
            CREATE UNIQUE INDEX UX_Loans_ActiveBook ON dbo.Loans(BookId) WHERE ReturnedAt IS NULL;
        END;

        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Loans_ActiveMember' AND object_id = OBJECT_ID(N'dbo.Loans'))
        BEGIN
            CREATE INDEX IX_Loans_ActiveMember ON dbo.Loans(MemberId) WHERE ReturnedAt IS NULL;
        END;

        IF NOT EXISTS (SELECT 1 FROM dbo.Books)
        BEGIN
            INSERT dbo.Books (Title, Author, Isbn) VALUES
                (N'The Pragmatic Programmer', N'Andrew Hunt & David Thomas', N'978-0201616224'),
                (N'Designing Data-Intensive Applications', N'Martin Kleppmann', N'978-1449373320'),
                (N'Clean Code', N'Robert C. Martin', N'978-0132350884'),
                (N'The Mythical Man-Month', N'Frederick P. Brooks Jr.', N'978-0201835953'),
                (N'Refactoring', N'Martin Fowler', N'978-0134757599'),
                (N'Working Effectively with Legacy Code', N'Michael C. Feathers', N'978-0131177055'),
                (N'Domain-Driven Design', N'Eric Evans', N'978-0321125217'),
                (N'SQL Server Query Tuning and Optimization', N'Benjamin Nevarez', N'978-1803242620');
        END;

        IF NOT EXISTS (SELECT 1 FROM dbo.Members)
        BEGIN
            INSERT dbo.Members (FullName, Email, IsActive) VALUES
                (N'Ada Lovelace', N'ada@example.com', 1),
                (N'Grace Hopper', N'grace@example.com', 1),
                (N'Alan Turing', N'alan@example.com', 0);
        END;
        GO

        CREATE OR ALTER FUNCTION dbo.fn_OutstandingFineBalance (@MemberId int)
        RETURNS decimal(10,2)
        AS
        BEGIN
            DECLARE @Amount decimal(10,2);

            SELECT @Amount = ISNULL(SUM(FineAmount), 0)
            FROM dbo.Loans
            WHERE MemberId = @MemberId
              AND FinePaid = 0
              AND ReturnedAt IS NOT NULL;

            RETURN @Amount;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_GetBooks
        AS
        BEGIN
            SET NOCOUNT ON;

            -- Select through nvarchar(max): a bare FOR JSON result is truncated
            -- at 2033 characters by SqlClient for procedure result sets.
            DECLARE @json nvarchar(max) = (
                SELECT
                    b.BookId,
                    b.Title,
                    b.Author,
                    b.Isbn,
                    b.IsAvailable
                FROM dbo.Books AS b
                ORDER BY b.Title
                FOR JSON PATH
            );

            SELECT @json;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_GetMembers
        AS
        BEGIN
            SET NOCOUNT ON;

            DECLARE @json nvarchar(max) = (
                SELECT
                    m.MemberId,
                    m.FullName,
                    m.Email,
                    m.IsActive,
                    m.JoinedAt,
                    (SELECT COUNT(*)
                     FROM dbo.Loans AS l
                     WHERE l.MemberId = m.MemberId
                       AND l.ReturnedAt IS NULL) AS ActiveLoans,
                    dbo.fn_OutstandingFineBalance(m.MemberId) AS OutstandingFines
                FROM dbo.Members AS m
                ORDER BY m.FullName
                FOR JSON PATH
            );

            SELECT @json;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_GetLoans
            @MemberId int = NULL
        AS
        BEGIN
            SET NOCOUNT ON;

            DECLARE @json nvarchar(max) = (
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
                    l.FinePaid,
                    CASE
                        WHEN l.ReturnedAt IS NULL AND SYSUTCDATETIME() > l.DueAt
                            THEN DATEDIFF(day, l.DueAt, SYSUTCDATETIME())
                        ELSE 0
                    END AS DaysOverdue
                FROM dbo.Loans AS l
                INNER JOIN dbo.Members AS m ON m.MemberId = l.MemberId
                INNER JOIN dbo.Books AS b ON b.BookId = l.BookId
                WHERE @MemberId IS NULL OR l.MemberId = @MemberId
                ORDER BY l.BorrowedAt DESC
                FOR JSON PATH
            );

            SELECT @json;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_BorrowBook
            @MemberId int,
            @BookId   int
        AS
        BEGIN
            SET NOCOUNT ON;
            SET XACT_ABORT ON;

            DECLARE @Now datetime2(0) = SYSUTCDATETIME();
            DECLARE @LoanPeriodDays int;
            DECLARE @MaxActiveLoans int;
            DECLARE @IsActive bit;
            DECLARE @IsAvailable bit;
            DECLARE @ActiveLoans int;
            DECLARE @OutstandingFines decimal(10,2);
            DECLARE @DueAt datetime2(0);
            DECLARE @LoanId int;

            BEGIN TRANSACTION;

            SELECT @LoanPeriodDays = LoanPeriodDays,
                   @MaxActiveLoans = MaxActiveLoans
            FROM dbo.LibrarySettings
            WHERE SettingId = 1;

            SELECT @IsActive = IsActive
            FROM dbo.Members WITH (UPDLOCK, HOLDLOCK)
            WHERE MemberId = @MemberId;

            IF @IsActive IS NULL
            BEGIN
                THROW 50002, N'Member not found.', 1;
            END;

            IF @IsActive = 0
            BEGIN
                THROW 50001, N'Member is inactive.', 1;
            END;

            SELECT @IsAvailable = IsAvailable
            FROM dbo.Books WITH (UPDLOCK, HOLDLOCK)
            WHERE BookId = @BookId;

            IF @IsAvailable IS NULL
            BEGIN
                THROW 50002, N'Book not found.', 1;
            END;

            IF @IsAvailable = 0
            BEGIN
                THROW 50001, N'Book is already on loan.', 1;
            END;

            SELECT @ActiveLoans = COUNT(*)
            FROM dbo.Loans WITH (UPDLOCK, HOLDLOCK)
            WHERE MemberId = @MemberId
              AND ReturnedAt IS NULL;

            IF @ActiveLoans >= @MaxActiveLoans
            BEGIN
                THROW 50001, N'Member has reached the active loan limit.', 1;
            END;

            SET @OutstandingFines = dbo.fn_OutstandingFineBalance(@MemberId);

            IF @OutstandingFines > 0
            BEGIN
                THROW 50001, N'Member has unpaid fines.', 1;
            END;

            SET @DueAt = DATEADD(day, @LoanPeriodDays, @Now);

            INSERT dbo.Loans (MemberId, BookId, BorrowedAt, DueAt)
            VALUES (@MemberId, @BookId, @Now, @DueAt);

            SET @LoanId = SCOPE_IDENTITY();

            UPDATE dbo.Books
            SET IsAvailable = 0
            WHERE BookId = @BookId;

            COMMIT TRANSACTION;

            DECLARE @json nvarchar(max) = (
                SELECT
                    @LoanId AS LoanId,
                    @MemberId AS MemberId,
                    @BookId AS BookId,
                    @DueAt AS DueAt
                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
            );

            SELECT @json;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_ReturnBook
            @LoanId int
        AS
        BEGIN
            SET NOCOUNT ON;
            SET XACT_ABORT ON;

            DECLARE @Now datetime2(0) = SYSUTCDATETIME();
            DECLARE @DueAt datetime2(0);
            DECLARE @BookId int;
            DECLARE @ReturnedAt datetime2(0);
            DECLARE @DailyFineRate decimal(6,2);
            DECLARE @DaysLate int;
            DECLARE @FineAmount decimal(8,2);

            BEGIN TRANSACTION;

            SELECT @DueAt = DueAt,
                   @BookId = BookId,
                   @ReturnedAt = ReturnedAt
            FROM dbo.Loans WITH (UPDLOCK, HOLDLOCK)
            WHERE LoanId = @LoanId;

            IF @DueAt IS NULL
            BEGIN
                THROW 50002, N'Loan not found.', 1;
            END;

            IF @ReturnedAt IS NOT NULL
            BEGIN
                THROW 50001, N'Loan has already been returned.', 1;
            END;

            SELECT @DailyFineRate = DailyFineRate
            FROM dbo.LibrarySettings
            WHERE SettingId = 1;

            SET @DaysLate = CASE
                WHEN @Now > @DueAt THEN DATEDIFF(day, @DueAt, @Now)
                ELSE 0
            END;

            SET @FineAmount = @DaysLate * @DailyFineRate;

            UPDATE dbo.Loans
            SET ReturnedAt = @Now,
                FineAmount = @FineAmount,
                FinePaid = CASE WHEN @FineAmount = 0 THEN 1 ELSE 0 END
            WHERE LoanId = @LoanId;

            UPDATE dbo.Books
            SET IsAvailable = 1
            WHERE BookId = @BookId;

            COMMIT TRANSACTION;

            DECLARE @json nvarchar(max) = (
                SELECT
                    @LoanId AS LoanId,
                    @DaysLate AS DaysLate,
                    @FineAmount AS FineAmount,
                    @Now AS ReturnedAt
                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
            );

            SELECT @json;
        END;
        GO

        CREATE OR ALTER PROCEDURE dbo.usp_PayMemberFines
            @MemberId int
        AS
        BEGIN
            SET NOCOUNT ON;
            SET XACT_ABORT ON;

            DECLARE @AmountPaid decimal(10,2);

            IF NOT EXISTS (SELECT 1 FROM dbo.Members WHERE MemberId = @MemberId)
            BEGIN
                THROW 50002, N'Member not found.', 1;
            END;

            BEGIN TRANSACTION;

            SELECT @AmountPaid = ISNULL(SUM(FineAmount), 0)
            FROM dbo.Loans WITH (UPDLOCK, HOLDLOCK)
            WHERE MemberId = @MemberId
              AND FinePaid = 0
              AND ReturnedAt IS NOT NULL;

            UPDATE dbo.Loans
            SET FinePaid = 1
            WHERE MemberId = @MemberId
              AND FinePaid = 0
              AND ReturnedAt IS NOT NULL;

            COMMIT TRANSACTION;

            DECLARE @json nvarchar(max) = (
                SELECT
                    @MemberId AS MemberId,
                    @AmountPaid AS AmountPaid
                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER
            );

            SELECT @json;
        END;
        """;
}
