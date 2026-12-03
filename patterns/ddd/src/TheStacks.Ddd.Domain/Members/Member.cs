using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Events;
using TheStacks.Ddd.Domain.Lending;

namespace TheStacks.Ddd.Domain.Members;

public sealed class Member : AggregateRoot
{
    private Member()
    {
    }

    private Member(MemberId id, string fullName, Email email, bool isActive, DateTime joinedAt)
    {
        Id = id;
        FullName = fullName;
        Email = email;
        IsActive = isActive;
        JoinedAt = joinedAt;
    }

    public MemberId Id { get; private set; }

    public string FullName { get; private set; } = string.Empty;

    public Email Email { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime JoinedAt { get; private set; }

    public static Member Register(string fullName, Email email, bool isActive, DateTime joinedAt)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new ArgumentException("A member name is required.", nameof(fullName));
        }

        return new Member(MemberId.None, fullName.Trim(), email, isActive, Utc.Normalize(joinedAt));
    }

    /// <summary>
    /// The member is the guardian of borrowing eligibility: status, the active
    /// loan limit, and any unpaid fine balance.
    /// </summary>
    public void EnsureCanBorrow(int activeLoans, Money outstandingFines, LibraryPolicy? policy = null)
    {
        policy ??= LibraryPolicy.Default;

        if (!IsActive)
        {
            throw new InactiveMemberException();
        }

        if (activeLoans >= policy.MaxActiveLoans)
        {
            throw new ActiveLoanLimitException();
        }

        if (outstandingFines.IsPositive)
        {
            throw new UnpaidFinesException();
        }
    }

    public void RecordFinesPaid(Money amountPaid, DateTime paidAt)
    {
        Record(new FinesPaid(Id, amountPaid, Utc.Normalize(paidAt)));
    }
}
