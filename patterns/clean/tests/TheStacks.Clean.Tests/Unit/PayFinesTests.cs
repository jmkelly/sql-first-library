using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Tests.Unit;

namespace TheStacks.Clean.Tests.Unit;

public sealed class PayFinesTests
{
    [Fact]
    public async Task PayFines_MarksEveryUnpaidReturnedFinePaid()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var first = world.AddReturnedUnpaidLoan(member, world.AddBook("First"), 1.50m);
        var second = world.AddReturnedUnpaidLoan(member, world.AddBook("Second"), 2.50m);
        var active = world.AddActiveLoan(member, world.AddBook("Active"));

        var result = await world.PayFines().ExecuteAsync(member.MemberId);

        Assert.Equal(4.00m, result.AmountPaid);
        Assert.True(first.FinePaid);
        Assert.True(second.FinePaid);
        Assert.False(active.FinePaid);
        Assert.True(world.UnitOfWork.Committed);
    }

    [Fact]
    public async Task NoOutstandingFines_ReturnsZero()
    {
        var world = new FakeWorld();
        var member = world.AddMember();

        var result = await world.PayFines().ExecuteAsync(member.MemberId);

        Assert.Equal(0m, result.AmountPaid);
    }

    [Fact]
    public async Task UnknownMember_IsNotFound()
    {
        var world = new FakeWorld();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => world.PayFines().ExecuteAsync(999));

        Assert.Equal("Member not found.", exception.Message);
    }
}
