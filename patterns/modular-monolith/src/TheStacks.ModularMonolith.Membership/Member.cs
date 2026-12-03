namespace TheStacks.ModularMonolith.Membership;

/// <summary>Internal to the membership module; never exposed across a boundary.</summary>
internal sealed class Member
{
    public int MemberId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime JoinedAt { get; set; }
}
