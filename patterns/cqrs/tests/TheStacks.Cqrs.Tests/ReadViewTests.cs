using System.Net;
using TheStacks.Cqrs.Infrastructure.ReadModel;

namespace TheStacks.Cqrs.Tests;

[Collection("cqrs-database")]
public sealed class ReadViewTests(CqrsFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public void ReadModelSql_TargetsProjectionViewsOnly()
    {
        Assert.Contains("read_BookView", ReadViewSql.Books);
        Assert.Contains("read_MemberView", ReadViewSql.Members);
        Assert.Contains("read_LoanView", ReadViewSql.Loans);
        Assert.Contains("read_LoanView", ReadViewSql.LoansByMember);

        Assert.DoesNotContain("FROM Members", ReadViewSql.Books);
        Assert.DoesNotContain("FROM Books", ReadViewSql.Members);
        Assert.DoesNotContain("FROM Loans", ReadViewSql.Loans);
        Assert.DoesNotContain("FROM Loans", ReadViewSql.LoansByMember);
    }

    [Fact]
    public async Task ReadViews_ExistAndAreBuiltOverTheWriteTables()
    {
        foreach (var view in new[] { "read_BookView", "read_MemberView", "read_LoanView" })
        {
            var exists = await fixture.ScalarAsync(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'view' AND name = $Name;",
                command => command.Parameters.AddWithValue("$Name", view));
            Assert.Equal(1, exists);
        }

        var memberDefinition = await fixture.ScalarStringAsync(
            "SELECT sql FROM sqlite_master WHERE type = 'view' AND name = 'read_MemberView';");
        Assert.Contains("FROM Loans", memberDefinition);
        Assert.Contains("OutstandingFines", memberDefinition);

        var loanDefinition = await fixture.ScalarStringAsync(
            "SELECT sql FROM sqlite_master WHERE type = 'view' AND name = 'read_LoanView';");
        Assert.Contains("FROM Loans", loanDefinition);
        Assert.Contains("JOIN Members", loanDefinition);
        Assert.Contains("JOIN Books", loanDefinition);
        Assert.Contains("DaysOverdue", loanDefinition);
    }

    [Fact]
    public async Task ApiReads_MatchTheReadViewsDirectly()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        var borrow = await Client.BorrowAsync(memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, borrow.StatusCode);
        var loanId = (await borrow.ReadJsonAsync()).GetProperty("LoanId").GetInt32();

        // The view computes ActiveLoans; the API must read that same number, not
        // count loans through an aggregate or a write-table query.
        var viewActiveLoans = await fixture.ScalarAsync(
            "SELECT ActiveLoans FROM read_MemberView WHERE MemberId = $MemberId;",
            command => command.Parameters.AddWithValue("$MemberId", memberId));
        Assert.Equal(1, viewActiveLoans);

        var members = await (await Client.GetAsync("/api/members")).ReadArrayAsync();
        var apiMember = Assert.Single(
            members,
            member => member.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(viewActiveLoans, apiMember.GetProperty("ActiveLoans").GetInt32());

        // The loan view resolves names; compare the row read by Dapper with the
        // same row read directly from the view.
        var viewBookTitle = await fixture.ScalarStringAsync(
            "SELECT BookTitle FROM read_LoanView WHERE LoanId = $LoanId;",
            command => command.Parameters.AddWithValue("$LoanId", loanId));
        var loans = await (await Client.GetAsync($"/api/loans?memberId={memberId}"))
            .ReadArrayAsync();
        var apiLoan = Assert.Single(loans);
        Assert.Equal(viewBookTitle, apiLoan.GetProperty("BookTitle").GetString());
        Assert.Equal(
            "Test Author",
            await fixture.ScalarStringAsync(
                "SELECT Author FROM read_BookView WHERE BookId = $BookId;",
                command => command.Parameters.AddWithValue("$BookId", bookId)));

        var viewBookCount = await fixture.ScalarAsync("SELECT COUNT(*) FROM read_BookView;");
        var apiBooks = await (await Client.GetAsync("/api/books")).ReadArrayAsync();
        Assert.Equal(viewBookCount, apiBooks.Length);
    }

    [Fact]
    public async Task ReadViews_AreLiveNotEventuallyConsistent()
    {
        var bookId = await fixture.CreateBookAsync();

        var before = await fixture.ScalarAsync(
            "SELECT IsAvailable FROM read_BookView WHERE BookId = $BookId;",
            command => command.Parameters.AddWithValue("$BookId", bookId));
        Assert.Equal(1, before);

        var memberId = await fixture.CreateMemberAsync();
        var borrow = await Client.BorrowAsync(memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, borrow.StatusCode);

        var after = await fixture.ScalarAsync(
            "SELECT IsAvailable FROM read_BookView WHERE BookId = $BookId;",
            command => command.Parameters.AddWithValue("$BookId", bookId));
        Assert.Equal(0, after);

        var loanId = (await borrow.ReadJsonAsync()).GetProperty("LoanId").GetInt32();
        var returned = await Client.PostAsync($"/api/loans/{loanId}/return", content: null);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);

        var finalState = await fixture.ScalarAsync(
            "SELECT IsAvailable FROM read_BookView WHERE BookId = $BookId;",
            command => command.Parameters.AddWithValue("$BookId", bookId));
        Assert.Equal(1, finalState);
    }
}
