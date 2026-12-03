namespace TheStacks.Cqrs.Infrastructure.ReadModel;

/// <summary>
/// The read side's SQL. SQLite has no user-defined schemas, so the old
/// <c>read.BookView</c> names become <c>read_BookView</c> and friends. The prefix
/// is doing the same job: these are projection views, and the Dapper queries
/// below never mention the write tables.
/// </summary>
public static class ReadViewSql
{
    public const string DropViews = """
        DROP VIEW IF EXISTS read_LoanView;
        DROP VIEW IF EXISTS read_MemberView;
        DROP VIEW IF EXISTS read_BookView;
        """;

    public const string CreateBookView = """
        CREATE VIEW read_BookView AS
        SELECT
            b.BookId,
            b.Title,
            b.Author,
            b.Isbn,
            b.IsAvailable
        FROM Books AS b;
        """;

    public const string CreateMemberView = """
        CREATE VIEW read_MemberView AS
        SELECT
            m.MemberId,
            m.FullName,
            m.Email,
            m.IsActive,
            m.JoinedAt,
            (
                SELECT COUNT(*)
                FROM Loans AS l
                WHERE l.MemberId = m.MemberId
                  AND l.ReturnedAt IS NULL
            ) AS ActiveLoans,
            CAST(COALESCE((
                SELECT SUM(l.FineAmount)
                FROM Loans AS l
                WHERE l.MemberId = m.MemberId
                  AND l.ReturnedAt IS NOT NULL
                  AND l.FinePaid = 0
            ), 0) AS TEXT) AS OutstandingFines
        FROM Members AS m;
        """;

    public const string CreateLoanView = """
        CREATE VIEW read_LoanView AS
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
                WHEN l.ReturnedAt IS NULL AND julianday('now') > julianday(l.DueAt)
                    THEN CAST(julianday('now') - julianday(l.DueAt) AS INTEGER)
                ELSE 0
            END AS DaysOverdue
        FROM Loans AS l
        INNER JOIN Members AS m ON m.MemberId = l.MemberId
        INNER JOIN Books AS b ON b.BookId = l.BookId;
        """;

    public const string Books = """
        SELECT
            BookId,
            Title,
            Author,
            Isbn,
            IsAvailable
        FROM read_BookView
        ORDER BY Title;
        """;

    public const string Members = """
        SELECT
            MemberId,
            FullName,
            Email,
            IsActive,
            JoinedAt,
            ActiveLoans,
            OutstandingFines
        FROM read_MemberView
        ORDER BY FullName;
        """;

    public const string Loans = """
        SELECT
            LoanId,
            MemberId,
            MemberName,
            BookId,
            BookTitle,
            BorrowedAt,
            DueAt,
            ReturnedAt,
            FineAmount,
            FinePaid,
            DaysOverdue
        FROM read_LoanView
        ORDER BY BorrowedAt DESC, LoanId DESC;
        """;

    public const string LoansByMember = """
        SELECT
            LoanId,
            MemberId,
            MemberName,
            BookId,
            BookTitle,
            BorrowedAt,
            DueAt,
            ReturnedAt,
            FineAmount,
            FinePaid,
            DaysOverdue
        FROM read_LoanView
        WHERE MemberId = @MemberId
        ORDER BY BorrowedAt DESC, LoanId DESC;
        """;
}
