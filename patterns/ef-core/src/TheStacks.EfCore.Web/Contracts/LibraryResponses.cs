namespace TheStacks.EfCore.Web.Contracts;

public sealed class BookResponse
{
    public int BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}

public sealed class MemberResponse
{
    public int MemberId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime JoinedAt { get; set; }

    public int ActiveLoans { get; set; }

    public decimal OutstandingFines { get; set; }
}

public sealed class LoanResponse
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

public sealed class BorrowResponse
{
    public int LoanId { get; set; }

    public int MemberId { get; set; }

    public int BookId { get; set; }

    public DateTime DueAt { get; set; }
}

public sealed class ReturnResponse
{
    public int LoanId { get; set; }

    public int DaysLate { get; set; }

    public decimal FineAmount { get; set; }

    public DateTime ReturnedAt { get; set; }
}

public sealed class PayFinesResponse
{
    public int MemberId { get; set; }

    public decimal AmountPaid { get; set; }
}
