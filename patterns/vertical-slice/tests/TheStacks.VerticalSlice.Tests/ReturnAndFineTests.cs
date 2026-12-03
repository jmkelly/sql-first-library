using System.Net;
using System.Text.Json;

namespace TheStacks.VerticalSlice.Tests;

[Collection("api")]
public sealed class ReturnAndFineTests : ContractTestBase
{
    public ReturnAndFineTests(ApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task OverdueReturn_AssessesDaysLateAndFine()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var borrowedResponse = await BorrowAsync(memberId, bookId);
        var borrowed = await ReadJsonAsync(borrowedResponse);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        await MoveLoanIntoPastAsync(loanId, daysLate: 5);

        using var response = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var returned = await ReadJsonAsync(response);
        AssertPropertyNames(returned, "LoanId", "DaysLate", "FineAmount", "ReturnedAt");
        Assert.Equal(loanId, returned.GetProperty("LoanId").GetInt32());
        Assert.Equal(5, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(2.50m, returned.GetProperty("FineAmount").GetDecimal());

        var returnedAt = returned.GetProperty("ReturnedAt").GetString();
        Assert.NotNull(returnedAt);
        Assert.EndsWith("Z", returnedAt);

        var books = await GetJsonAsync("/api/books");
        var book = books.EnumerateArray()
            .Single(entry => entry.GetProperty("BookId").GetInt32() == bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());

        var loans = await GetJsonAsync($"/api/loans?memberId={memberId}");
        var loan = Assert.Single(loans.EnumerateArray());
        Assert.Equal(2.50m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());

        var members = await GetJsonAsync("/api/members");
        var member = members.EnumerateArray()
            .Single(entry => entry.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(2.50m, member.GetProperty("OutstandingFines").GetDecimal());
    }

    [Fact]
    public async Task OnTimeReturn_HasZeroFineAndIsRecordedAsPaid()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var borrowedResponse = await BorrowAsync(memberId, bookId);
        var borrowed = await ReadJsonAsync(borrowedResponse);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        using var response = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var returned = await ReadJsonAsync(response);
        Assert.Equal(0, returned.GetProperty("DaysLate").GetInt32());
        Assert.Equal(0m, returned.GetProperty("FineAmount").GetDecimal());

        var loans = await GetJsonAsync($"/api/loans?memberId={memberId}");
        var loan = Assert.Single(loans.EnumerateArray());
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.True(loan.GetProperty("FinePaid").GetBoolean());

        var members = await GetJsonAsync("/api/members");
        var member = members.EnumerateArray()
            .Single(entry => entry.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());
    }

    [Fact]
    public async Task ReturnAlreadyReturnedLoan_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var borrowedResponse = await BorrowAsync(memberId, bookId);
        var borrowed = await ReadJsonAsync(borrowedResponse);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        using var firstReturn = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, firstReturn.StatusCode);

        using var secondReturn = await ReturnAsync(loanId);

        await AssertErrorAsync(
            secondReturn,
            HttpStatusCode.BadRequest,
            "Loan has already been returned.");
    }

    [Fact]
    public async Task UnknownLoan_Returns404()
    {
        using var response = await ReturnAsync(999_999);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Loan not found.");
    }

    [Fact]
    public async Task UnknownMemberPayFines_Returns404()
    {
        using var response = await PayFinesAsync(999_999);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
    }

    [Fact]
    public async Task PayFinesWithNoBalance_ReturnsZero()
    {
        var memberId = await CreateMemberAsync();

        using var response = await PayFinesAsync(memberId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var paid = await ReadJsonAsync(response);
        AssertPropertyNames(paid, "MemberId", "AmountPaid");
        Assert.Equal(memberId, paid.GetProperty("MemberId").GetInt32());
        Assert.Equal(0m, paid.GetProperty("AmountPaid").GetDecimal());
    }
}
