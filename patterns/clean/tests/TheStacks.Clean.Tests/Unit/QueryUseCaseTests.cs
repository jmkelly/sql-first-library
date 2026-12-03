using TheStacks.Clean.Tests.Unit;

namespace TheStacks.Clean.Tests.Unit;

public sealed class QueryUseCaseTests
{
    [Fact]
    public async Task GetBooks_MapsTheCatalogueInTitleOrder()
    {
        var world = new FakeWorld();
        world.AddBook("Zebra");
        world.AddBook("Alpha");

        var books = await world.GetBooks().ExecuteAsync();

        Assert.Equal(["Alpha", "Zebra"], books.Select(book => book.Title));
        Assert.All(books, book =>
        {
            Assert.True(book.BookId > 0);
            Assert.False(string.IsNullOrWhiteSpace(book.Author));
            Assert.False(string.IsNullOrWhiteSpace(book.Isbn));
            Assert.True(book.IsAvailable);
        });
    }

    [Fact]
    public async Task GetMembers_CombinesLoanCountAndFineBalance()
    {
        var world = new FakeWorld();
        var zoe = world.AddMember("Zoe Zephyr");
        var amy = world.AddMember("Amy Adams");

        world.AddActiveLoan(amy, world.AddBook("Active"));
        world.AddReturnedUnpaidLoan(amy, world.AddBook("Returned"), 1.50m);
        world.AddReturnedUnpaidLoan(zoe, world.AddBook("Paid?"), 0.50m);

        var members = await world.GetMembers().ExecuteAsync();

        Assert.Equal(["Amy Adams", "Zoe Zephyr"], members.Select(member => member.FullName));

        var amyView = members.Single(member => member.MemberId == amy.MemberId);
        Assert.Equal(1, amyView.ActiveLoans);
        Assert.Equal(1.50m, amyView.OutstandingFines);

        var zoeView = members.Single(member => member.MemberId == zoe.MemberId);
        Assert.Equal(0, zoeView.ActiveLoans);
        Assert.Equal(0.50m, zoeView.OutstandingFines);
    }

    [Fact]
    public async Task GetLoans_FiltersByMemberAndComputesOverdueDays()
    {
        var world = new FakeWorld();
        var firstMember = world.AddMember("First Member");
        var secondMember = world.AddMember("Second Member");

        var overdue = world.AddActiveLoan(
            firstMember,
            world.AddBook("Overdue"),
            FakeWorld.Now.AddDays(-16));
        var returned = world.AddReturnedUnpaidLoan(
            secondMember,
            world.AddBook("Returned"),
            0.50m);

        var firstLoans = await world.GetLoans().ExecuteAsync(firstMember.MemberId);
        var firstLoan = Assert.Single(firstLoans);
        Assert.Equal(overdue.LoanId, firstLoan.LoanId);
        Assert.Equal(2, firstLoan.DaysOverdue);
        Assert.Null(firstLoan.ReturnedAt);

        var secondLoans = await world.GetLoans().ExecuteAsync(secondMember.MemberId);
        var secondLoan = Assert.Single(secondLoans);
        Assert.Equal(returned.LoanId, secondLoan.LoanId);
        Assert.Equal(0, secondLoan.DaysOverdue);
        Assert.NotNull(secondLoan.ReturnedAt);

        var allLoans = await world.GetLoans().ExecuteAsync();
        Assert.Equal(2, allLoans.Count);
    }

    [Fact]
    public async Task GetLoans_ReturnsEmptyForMemberWithNoLoans()
    {
        var world = new FakeWorld();
        var member = world.AddMember();

        var loans = await world.GetLoans().ExecuteAsync(member.MemberId);

        Assert.Empty(loans);
    }
}
