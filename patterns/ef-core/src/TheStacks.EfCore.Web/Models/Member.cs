namespace TheStacks.EfCore.Web.Models;

public sealed class Member
{
    public int MemberId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime JoinedAt { get; set; }

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
