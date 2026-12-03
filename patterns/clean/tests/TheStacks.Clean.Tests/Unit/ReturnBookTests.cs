using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Domain;
using TheStacks.Clean.Tests.Unit;

namespace TheStacks.Clean.Tests.Unit;

public sealed class ReturnBookTests
{
    [Fact]
    public async Task OverdueLoan_AssessesWholeDaysAndFine()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var book = world.AddBook();
        var loan = world.AddActiveLoan(member, book, FakeWorld.Now.AddDays(-19));

        var result = await world.ReturnBook().ExecuteAsync(loan.LoanId);

        Assert.Equal(5, result.DaysLate);
        Assert.Equal(2.50m, result.FineAmount);
        Assert.Equal(FakeWorld.Now, result.ReturnedAt);
        Assert.Equal(FakeWorld.Now, loan.ReturnedAt);
        Assert.Equal(2.50m, loan.FineAmount);
        Assert.False(loan.FinePaid);
        Assert.True(book.IsAvailable);
        Assert.True(world.UnitOfWork.Committed);
    }

    [Fact]
    public async Task OnTimeLoan_HasZeroFineAndIsPaid()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var book = world.AddBook();
        var loan = world.AddActiveLoan(member, book);

        var result = await world.ReturnBook().ExecuteAsync(loan.LoanId);

        Assert.Equal(0, result.DaysLate);
        Assert.Equal(0m, result.FineAmount);
        Assert.True(loan.FinePaid);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task AlreadyReturnedLoan_IsRejected()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var book = world.AddBook();
        var loan = world.AddReturnedUnpaidLoan(member, book, 1.50m);

        var exception = await Assert.ThrowsAsync<RuleViolationException>(
            () => world.ReturnBook().ExecuteAsync(loan.LoanId));

        Assert.Equal("Loan has already been returned.", exception.Message);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task UnknownLoan_IsNotFound()
    {
        var world = new FakeWorld();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => world.ReturnBook().ExecuteAsync(999));

        Assert.Equal("Loan not found.", exception.Message);
    }
}
