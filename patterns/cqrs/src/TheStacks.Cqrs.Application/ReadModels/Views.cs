namespace TheStacks.Cqrs.Application.ReadModels;

// These are deliberately mutable classes rather than positional records:
// SQLite's ADO.NET provider reports integers as Int64, so Dapper needs property
// setters to convert values (Int64 -> int/bool, TEXT -> DateTime/decimal).
// The write-side command results remain records.

/// <summary>One row of read_BookView, shaped exactly like the public Book JSON.</summary>
public sealed class BookView
{
    public int BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}

/// <summary>
/// One row of read_MemberView. ActiveLoans and OutstandingFines are computed in
/// the view, so the read path never joins or loads a write aggregate.
/// </summary>
public sealed class MemberView
{
    public int MemberId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime JoinedAt { get; set; }

    public int ActiveLoans { get; set; }

    public decimal OutstandingFines { get; set; }
}

/// <summary>
/// One row of read_LoanView. The view resolves member and book names and computes
/// DaysOverdue, so the read model is the page's shape rather than the aggregate's.
/// </summary>
public sealed class LoanView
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

    public int DaysOverdue { get; set; }
}
