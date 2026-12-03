using System.Net;
using System.Text.Json;

namespace TheStacks.Dapper.Tests;

[Collection("dapper-database")]
public sealed class ReturnTests : ApiTestBase
{
    public ReturnTests(DapperApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = await BorrowedLoanIdAsync(await BorrowAsync(memberId, bookId));

        await BackdateLoanAsync(loanId, daysLate: 5);

        var active = Assert.Single(ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}")));
        Assert.Equal(5, active.GetProperty("DaysOverdue").GetInt32());

        using var response = await ReturnAsync(loanId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal(4, body.EnumerateObject().Count());
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, body.GetProperty("FineAmount").GetDecimal());

        var returnedAt = body.GetProperty("ReturnedAt").GetDateTime();
        Assert.InRange(returnedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));

        var loan = Assert.Single(ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}")));
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(JsonValueKind.String, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var member = Assert.Single(
            ReadArray(await GetJsonAsync("/api/members")),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());

        var book = Assert.Single(
            ReadArray(await GetJsonAsync("/api/books")),
            item => item.GetProperty("BookId").GetInt32() == bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task OnTimeReturn_RecordsZeroFineAsPaid()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = await BorrowedLoanIdAsync(await BorrowAsync(memberId, bookId));

        using var response = await ReturnAsync(loanId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJsonAsync(response);
        Assert.Equal(loanId, body.GetProperty("LoanId").GetInt32());
        Assert.Equal(0, body.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, body.GetProperty("FineAmount").GetDecimal());

        var loan = Assert.Single(ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}")));
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var book = Assert.Single(
            ReadArray(await GetJsonAsync("/api/books")),
            item => item.GetProperty("BookId").GetInt32() == bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_AndPayingClearsIt()
    {
        var memberId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        var loanId = await BorrowedLoanIdAsync(await BorrowAsync(memberId, firstBookId));
        await BackdateLoanAsync(loanId, daysLate: 3);
        using var returned = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);

        using var blocked = await BorrowAsync(memberId, secondBookId);
        await AssertErrorAsync(blocked, HttpStatusCode.BadRequest, "Member has unpaid fines.");

        var memberBefore = Assert.Single(
            ReadArray(await GetJsonAsync("/api/members")),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(1.50m, memberBefore.GetProperty("OutstandingFines").GetDecimal());

        using var paid = await PayFinesAsync(memberId);
        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);

        var paidBody = await ReadJsonAsync(paid);
        Assert.Equal(memberId, paidBody.GetProperty("MemberId").GetInt32());
        Assert.Equal(1.50m, paidBody.GetProperty("AmountPaid").GetDecimal());

        var memberAfter = Assert.Single(
            ReadArray(await GetJsonAsync("/api/members")),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(0m, memberAfter.GetProperty("OutstandingFines").GetDecimal());

        var loanAfter = Assert.Single(
            ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}")),
            item => item.GetProperty("LoanId").GetInt32() == loanId);
        Assert.True(loanAfter.GetProperty("FinePaid").GetBoolean());

        using var borrowedAgain = await BorrowAsync(memberId, secondBookId);
        Assert.Equal(HttpStatusCode.Created, borrowedAgain.StatusCode);
    }

    [Fact]
    public async Task ReturningAlreadyReturnedLoan_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = await BorrowedLoanIdAsync(await BorrowAsync(memberId, bookId));

        using var first = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await ReturnAsync(loanId);
        await AssertErrorAsync(second, HttpStatusCode.BadRequest, "Loan has already been returned.");
    }
}
