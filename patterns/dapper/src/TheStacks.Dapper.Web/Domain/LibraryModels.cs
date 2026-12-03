namespace TheStacks.Dapper.Web.Domain;

/// <summary>
/// Read models returned by the API. The repository maps SQLite columns onto
/// the settable properties; property names are the public JSON contract.
/// </summary>
public sealed class Book
{
    public int BookId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}

public sealed class Member
{
    public int MemberId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime JoinedAt { get; set; }
    public int ActiveLoans { get; set; }
    public decimal OutstandingFines { get; set; }
}

public sealed record Loan(
    int LoanId,
    int MemberId,
    string MemberName,
    int BookId,
    string BookTitle,
    DateTime BorrowedAt,
    DateTime DueAt,
    DateTime? ReturnedAt,
    decimal FineAmount,
    bool FinePaid,
    int DaysOverdue);

/// <summary>A loan row before the service projects the read-only DaysOverdue field.</summary>
public sealed class LoanRow
{
    public int LoanId { get; set; }
    public int MemberId { get; set; }
    public string MemberName { get; set; } = string.Empty;
    public int BookId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public DateTime BorrowedAt { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public decimal FineAmount { get; set; }
    public bool FinePaid { get; set; }
}

/// <summary>The single row of library policy the service reads inside a write transaction.</summary>
public sealed class LibrarySettings
{
    public int LoanPeriodDays { get; set; }
    public int MaxActiveLoans { get; set; }
    public decimal DailyFineRate { get; set; }
}

/// <summary>The columns needed to evaluate a borrow, read inside BEGIN IMMEDIATE.</summary>
public sealed class MemberState
{
    public int MemberId { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>The columns needed to evaluate availability, read inside BEGIN IMMEDIATE.</summary>
public sealed class BookState
{
    public int BookId { get; set; }
    public bool IsAvailable { get; set; }
}

/// <summary>The columns needed to return a loan, read inside BEGIN IMMEDIATE.</summary>
public sealed class LoanState
{
    public int LoanId { get; set; }
    public int BookId { get; set; }
    public DateTime DueAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
}
