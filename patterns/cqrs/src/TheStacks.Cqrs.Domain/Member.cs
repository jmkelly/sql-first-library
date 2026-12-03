namespace TheStacks.Cqrs.Domain;

/// <summary>
/// The member write aggregate. Membership status and the eligibility rules that
/// belong to a member live here; the handler supplies counts from the write tables.
/// </summary>
public sealed class Member
{
    private Member()
    {
    }

    public Member(string fullName, string email, bool isActive, DateTime joinedAt)
    {
        FullName = fullName;
        Email = email;
        IsActive = isActive;
        JoinedAt = joinedAt;
    }

    public int MemberId { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTime JoinedAt { get; private set; }

    /// <summary>Rule: an inactive member may not borrow.</summary>
    public void EnsureActive()
    {
        if (!IsActive)
        {
            throw new DomainRuleException("Member is inactive.");
        }
    }

    /// <summary>
    /// Rules 1, 4 and 7: fewer than the maximum active loans and no unpaid fines.
    /// The book checks happen before this so the documented error precedence matches
    /// the reference implementation.
    /// </summary>
    public void EnsureCanBorrow(int activeLoans, decimal outstandingFines, int maxActiveLoans)
    {
        if (activeLoans >= maxActiveLoans)
        {
            throw new DomainRuleException("Member has reached the active loan limit.");
        }

        if (outstandingFines > 0m)
        {
            throw new DomainRuleException("Member has unpaid fines.");
        }
    }

    /// <summary>
    /// Pays every returned, unpaid fine for this member and returns the total.
    /// The loans must already belong to this member; the repository loads them.
    /// </summary>
    public decimal SettleFines(IEnumerable<Loan> loans)
    {
        decimal total = 0m;

        foreach (var loan in loans)
        {
            if (loan.MemberId != MemberId)
            {
                throw new InvalidOperationException("Cannot settle a fine for another member's loan.");
            }

            total += loan.SettleFine();
        }

        return total;
    }
}
