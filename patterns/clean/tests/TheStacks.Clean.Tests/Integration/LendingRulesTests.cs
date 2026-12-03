using System.Net;
using System.Text.Json;

namespace TheStacks.Clean.Tests.Integration;

[Collection("clean-api")]
public sealed class LendingRulesTests(CleanApiFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await ApiTestHelpers.BorrowAsync(Client, memberId, bookId);

        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 5);

        using var response = await Client.PostAsync($"/api/loans/{loanId}/return", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ApiTestHelpers.ReadObjectAsync(response);
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, body.GetProperty("FineAmount").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("ReturnedAt").ValueKind);

        var loan = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, $"/api/loans?memberId={memberId}"),
            "LoanId",
            loanId);
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/members"),
            "MemberId",
            memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());
        Assert.Equal(0, member.GetProperty("ActiveLoans").GetInt32());

        var book = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/books"),
            "BookId",
            bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFineAndIsRecordedAsPaid()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await ApiTestHelpers.BorrowAsync(Client, memberId, bookId);

        using var response = await Client.PostAsync($"/api/loans/{loanId}/return", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ApiTestHelpers.ReadObjectAsync(response);
        Assert.Equal(0, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, body.GetProperty("FineAmount").GetDecimal());

        var loan = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, $"/api/loans?memberId={memberId}"),
            "LoanId",
            loanId);
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var member = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/members"),
            "MemberId",
            memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/books"),
            "BookId",
            bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnpaidFineBlocksBorrowing_AndPayingClearsIt()
    {
        var memberId = await fixture.CreateMemberAsync();
        var firstBookId = await fixture.CreateBookAsync();
        var secondBookId = await fixture.CreateBookAsync();

        var loanId = await ApiTestHelpers.BorrowAsync(Client, memberId, firstBookId);
        await fixture.MoveLoanIntoPastAsync(loanId, daysLate: 3);

        using (var returned = await Client.PostAsync($"/api/loans/{loanId}/return", null))
        {
            Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
            var body = await ApiTestHelpers.ReadObjectAsync(returned);
            Assert.Equal(1.50m, body.GetProperty("FineAmount").GetDecimal());
        }

        using (var blocked = await ApiTestHelpers.PostBorrowAsync(Client, memberId, secondBookId))
        {
            Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
            Assert.Equal("Member has unpaid fines.", await ApiTestHelpers.ReadErrorAsync(blocked));
        }

        using (var paid = await Client.PostAsync($"/api/members/{memberId}/pay-fines", null))
        {
            Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
            var body = await ApiTestHelpers.ReadObjectAsync(paid);
            Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
            Assert.Equal(1.50m, body.GetProperty("AmountPaid").GetDecimal());
        }

        var member = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/members"),
            "MemberId",
            memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        var loan = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, $"/api/loans?memberId={memberId}"),
            "LoanId",
            loanId);
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        using var newLoan = await ApiTestHelpers.PostBorrowAsync(Client, memberId, secondBookId);
        Assert.Equal(HttpStatusCode.Created, newLoan.StatusCode);
    }

    [Fact]
    public async Task PayFines_WithNoOutstandingFine_ReturnsZero()
    {
        var memberId = await fixture.CreateMemberAsync();

        using var response = await Client.PostAsync($"/api/members/{memberId}/pay-fines", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiTestHelpers.ReadObjectAsync(response);
        Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
        Assert.Equal(0m, body.GetProperty("AmountPaid").GetDecimal());
    }

    [Fact]
    public async Task ReturningAnAlreadyReturnedLoan_IsRejected()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await ApiTestHelpers.BorrowAsync(Client, memberId, bookId);

        using (var first = await Client.PostAsync($"/api/loans/{loanId}/return", null))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        using var second = await Client.PostAsync($"/api/loans/{loanId}/return", null);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal("Loan has already been returned.", await ApiTestHelpers.ReadErrorAsync(second));
    }
}
