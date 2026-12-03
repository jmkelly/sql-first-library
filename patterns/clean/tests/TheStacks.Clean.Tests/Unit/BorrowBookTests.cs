using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Domain;
using TheStacks.Clean.Tests.Unit;

namespace TheStacks.Clean.Tests.Unit;

public sealed class BorrowBookTests
{
    [Fact]
    public async Task BorrowHappyPath_CommitsLoanAndTakesBookOffShelf()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var book = world.AddBook();

        var result = await world.BorrowBook().ExecuteAsync(member.MemberId, book.BookId);

        Assert.Equal(member.MemberId, result.MemberId);
        Assert.Equal(book.BookId, result.BookId);
        Assert.Equal(FakeWorld.Now.AddDays(14), result.DueAt);
        Assert.False(book.IsAvailable);
        Assert.Single(world.Loans.Items);
        Assert.Equal(1, world.UnitOfWork.TransactionCount);
        Assert.True(world.UnitOfWork.Committed);
    }

    [Fact]
    public async Task InactiveMember_IsRejected()
    {
        var world = new FakeWorld();
        var member = world.AddMember(isActive: false);
        var book = world.AddBook();

        var exception = await Assert.ThrowsAsync<RuleViolationException>(
            () => world.BorrowBook().ExecuteAsync(member.MemberId, book.BookId));

        Assert.Equal("Member is inactive.", exception.Message);
        Assert.True(book.IsAvailable);
    }

    [Fact]
    public async Task UnknownMember_IsNotFound()
    {
        var world = new FakeWorld();
        var book = world.AddBook();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => world.BorrowBook().ExecuteAsync(999, book.BookId));

        Assert.Equal("Member not found.", exception.Message);
    }

    [Fact]
    public async Task UnknownBook_IsNotFound()
    {
        var world = new FakeWorld();
        var member = world.AddMember();

        var exception = await Assert.ThrowsAsync<NotFoundException>(
            () => world.BorrowBook().ExecuteAsync(member.MemberId, 999));

        Assert.Equal("Book not found.", exception.Message);
    }

    [Fact]
    public async Task BookAlreadyOnLoan_IsRejected()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        var otherMember = world.AddMember();
        var book = world.AddBook();
        world.AddActiveLoan(member, book);

        var exception = await Assert.ThrowsAsync<RuleViolationException>(
            () => world.BorrowBook().ExecuteAsync(otherMember.MemberId, book.BookId));

        Assert.Equal("Book is already on loan.", exception.Message);
    }

    [Fact]
    public async Task FourthActiveLoan_HitsTheLimit()
    {
        var world = new FakeWorld();
        var member = world.AddMember();

        for (var i = 0; i < 3; i++)
        {
            world.AddActiveLoan(member, world.AddBook($"Borrowed {i}"));
        }

        var fourthBook = world.AddBook("Fourth");

        var exception = await Assert.ThrowsAsync<RuleViolationException>(
            () => world.BorrowBook().ExecuteAsync(member.MemberId, fourthBook.BookId));

        Assert.Equal("Member has reached the active loan limit.", exception.Message);
        Assert.True(fourthBook.IsAvailable);
    }

    [Fact]
    public async Task UnpaidFines_BlockBorrowing()
    {
        var world = new FakeWorld();
        var member = world.AddMember();
        world.AddReturnedUnpaidLoan(member, world.AddBook("Returned"), 1.50m);
        var nextBook = world.AddBook("Next");

        var exception = await Assert.ThrowsAsync<RuleViolationException>(
            () => world.BorrowBook().ExecuteAsync(member.MemberId, nextBook.BookId));

        Assert.Equal("Member has unpaid fines.", exception.Message);
        Assert.True(nextBook.IsAvailable);
    }

    [Fact]
    public async Task FailedBorrow_DoesNotCommit()
    {
        var world = new FakeWorld();
        var member = world.AddMember(isActive: false);
        var book = world.AddBook();

        await Assert.ThrowsAsync<RuleViolationException>(
            () => world.BorrowBook().ExecuteAsync(member.MemberId, book.BookId));

        Assert.False(world.UnitOfWork.Committed);
        Assert.Equal(0, world.UnitOfWork.SaveCount);
        Assert.Empty(world.Loans.Items);
    }
}
