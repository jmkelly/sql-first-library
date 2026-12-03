namespace TheStacks.Clean.Domain;

/// <summary>
/// A library member. Active status is a local invariant; the loan limit and
/// fine balance are facts the application use case supplies.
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

    public static Member Rehydrate(int memberId, string fullName, string email, bool isActive, DateTime joinedAt) =>
        new(fullName, email, isActive, joinedAt)
        {
            MemberId = memberId
        };

    public void EnsureActive()
    {
        if (!IsActive)
        {
            throw new RuleViolationException("Member is inactive.");
        }
    }
}
