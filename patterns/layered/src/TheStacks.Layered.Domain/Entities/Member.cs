namespace TheStacks.Layered.Domain.Entities;

/// <summary>
/// A library member. Lending eligibility is decided by the application
/// service from the active flag and the member's loans.
/// </summary>
public sealed class Member
{
    public int MemberId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime JoinedAt { get; set; }
}
