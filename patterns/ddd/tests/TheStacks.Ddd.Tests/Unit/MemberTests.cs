using TheStacks.Ddd.Domain.Events;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Tests.Unit;

public sealed class MemberTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void InactiveMemberCannotBorrow()
    {
        var member = Member.Register("Alan Turing", new Email("alan@example.com"), false, Now);

        var error = Assert.Throws<InactiveMemberException>(
            () => member.EnsureCanBorrow(0, Money.Zero));

        Assert.Equal("Member is inactive.", error.Message);
    }

    [Fact]
    public void MemberAtLoanLimitCannotBorrow()
    {
        var member = Member.Register("Ada Lovelace", new Email("ada@example.com"), true, Now);

        var error = Assert.Throws<ActiveLoanLimitException>(
            () => member.EnsureCanBorrow(LibraryPolicy.Default.MaxActiveLoans, Money.Zero));

        Assert.Equal("Member has reached the active loan limit.", error.Message);
    }

    [Fact]
    public void MemberWithUnpaidFinesCannotBorrow()
    {
        var member = Member.Register("Grace Hopper", new Email("grace@example.com"), true, Now);

        var error = Assert.Throws<UnpaidFinesException>(
            () => member.EnsureCanBorrow(0, new Money(0.50m)));

        Assert.Equal("Member has unpaid fines.", error.Message);
    }

    [Fact]
    public void EligibleMemberCanBorrow()
    {
        var member = Member.Register("Ada Lovelace", new Email("ada@example.com"), true, Now);

        var exception = Record.Exception(
            () => member.EnsureCanBorrow(2, Money.Zero));

        Assert.Null(exception);
    }

    [Fact]
    public void PayingFinesRecordsDomainEventAndCanBeCleared()
    {
        var member = Member.Register("Ada Lovelace", new Email("ada@example.com"), true, Now);
        var paidAt = Now.AddDays(20);

        member.RecordFinesPaid(new Money(1.50m), paidAt);

        var domainEvent = Assert.IsType<FinesPaid>(Assert.Single(member.DomainEvents));
        Assert.Equal(member.Id, domainEvent.MemberId);
        Assert.Equal(new Money(1.50m), domainEvent.AmountPaid);
        Assert.Equal(paidAt, domainEvent.OccurredAt);

        member.ClearDomainEvents();

        Assert.Empty(member.DomainEvents);
    }
}
