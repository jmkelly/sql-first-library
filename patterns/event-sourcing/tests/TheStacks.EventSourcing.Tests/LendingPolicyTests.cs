using TheStacks.EventSourcing.Domain;

namespace TheStacks.EventSourcing.Tests;

public sealed class LendingPolicyTests
{
    private static readonly MemberSnapshot ActiveMember =
        new(1, "Ada Lovelace", "ada@example.com", true, DateTime.UtcNow);

    private static readonly BookSnapshot AvailableBook =
        new(1, "The Pragmatic Programmer", "Andrew Hunt", "978-0201616224", true);

    [Fact]
    public void InactiveMember_IsRejectedWithTheContractMessage()
    {
        var member = ActiveMember with { IsActive = false };

        var exception = Assert.Throws<MemberInactiveException>(
            () => Evaluate(member));

        Assert.Equal("Member is inactive.", exception.Message);
    }

    [Fact]
    public void UnavailableBook_IsRejectedWithTheContractMessage()
    {
        var book = AvailableBook with { IsAvailable = false };

        var exception = Assert.Throws<BookAlreadyOnLoanException>(
            () => Evaluate(book: book));

        Assert.Equal("Book is already on loan.", exception.Message);
    }

    [Fact]
    public void ThreeActiveLoans_IsRejectedWithTheContractMessage()
    {
        var exception = Assert.Throws<LoanLimitReachedException>(
            () => Evaluate(activeLoans: 3));

        Assert.Equal("Member has reached the active loan limit.", exception.Message);
    }

    [Fact]
    public void UnpaidFines_AreRejectedWithTheContractMessage()
    {
        var exception = Assert.Throws<UnpaidFinesException>(
            () => Evaluate(fines: new Money(0.50m)));

        Assert.Equal("Member has unpaid fines.", exception.Message);
    }

    [Fact]
    public void EligibleMember_IsAllowed()
    {
        Evaluate(activeLoans: 2, fines: Money.Zero);
    }

    private static void Evaluate(
        MemberSnapshot? member = null,
        BookSnapshot? book = null,
        int activeLoans = 0,
        Money? fines = null)
    {
        LendingPolicy.EnsureCanBorrow(
            member ?? ActiveMember,
            book ?? AvailableBook,
            activeLoans,
            fines ?? Money.Zero,
            LibrarySettings.Default);
    }
}
