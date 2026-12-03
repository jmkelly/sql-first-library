using System.Net;
using System.Text.Json;

namespace TheStacks.VerticalSlice.Tests;

[Collection("api")]
public sealed class BorrowTests : ContractTestBase
{
    public BorrowTests(ApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201AndMarksBookUnavailable()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var response = await BorrowAsync(memberId, bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loan = await ReadJsonAsync(response);
        AssertPropertyNames(loan, "LoanId", "MemberId", "BookId", "DueAt");

        var loanId = loan.GetProperty("LoanId").GetInt32();
        Assert.True(loanId > 0);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());

        var dueAtText = loan.GetProperty("DueAt").GetString();
        Assert.NotNull(dueAtText);
        Assert.EndsWith("Z", dueAtText);

        var dueAt = loan.GetProperty("DueAt").GetDateTime();
        Assert.InRange(dueAt, DateTime.UtcNow.AddDays(13), DateTime.UtcNow.AddDays(15));

        var books = await GetJsonAsync("/api/books");
        var book = books.EnumerateArray()
            .Single(entry => entry.GetProperty("BookId").GetInt32() == bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var loans = await GetJsonAsync($"/api/loans?memberId={memberId}");
        var listed = Assert.Single(loans.EnumerateArray());
        Assert.Equal(loanId, listed.GetProperty("LoanId").GetInt32());
        Assert.Equal(
            book.GetProperty("Title").GetString(),
            listed.GetProperty("BookTitle").GetString());
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0, listed.GetProperty("DaysOverdue").GetInt32());
    }

    [Fact]
    public async Task SecondBorrowOfSameBook_Returns400()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var first = await BorrowAsync(firstMemberId, bookId);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using var second = await BorrowAsync(secondMemberId, bookId);
        await AssertErrorAsync(second, HttpStatusCode.BadRequest, "Book is already on loan.");
    }

    [Fact]
    public async Task InactiveMember_Returns400()
    {
        var memberId = await CreateMemberAsync(isActive: false);
        var bookId = await CreateBookAsync();

        using var response = await BorrowAsync(memberId, bookId);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Member is inactive.");
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookIds = new List<int>
        {
            await CreateBookAsync(),
            await CreateBookAsync(),
            await CreateBookAsync(),
            await CreateBookAsync()
        };

        for (var index = 0; index < 3; index++)
        {
            using var response = await BorrowAsync(memberId, bookIds[index]);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        using var fourth = await BorrowAsync(memberId, bookIds[3]);

        await AssertErrorAsync(
            fourth,
            HttpStatusCode.BadRequest,
            "Member has reached the active loan limit.");
    }

    [Fact]
    public async Task ConcurrentBorrowsOfSameBook_OnlyOneSucceeds()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        var responses = await Task.WhenAll(
            BorrowAsync(firstMemberId, bookId),
            BorrowAsync(secondMemberId, bookId));

        try
        {
            Assert.Equal(
                1,
                responses.Count(response => response.StatusCode == HttpStatusCode.Created));

            var conflict = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await AssertErrorAsync(
                conflict,
                HttpStatusCode.BadRequest,
                "Book is already on loan.");

            Assert.Equal(1, await CountActiveLoansAsync(bookId));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task UnknownMember_Returns404()
    {
        var bookId = await CreateBookAsync();

        using var response = await BorrowAsync(999_999, bookId);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Member not found.");
    }

    [Fact]
    public async Task UnknownBook_Returns404()
    {
        var memberId = await CreateMemberAsync();

        using var response = await BorrowAsync(memberId, 999_999);

        await AssertErrorAsync(response, HttpStatusCode.NotFound, "Book not found.");
    }

    [Fact]
    public async Task UnpaidFine_BlocksBorrowing_UntilItIsPaid()
    {
        var memberId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        using var borrowedResponse = await BorrowAsync(memberId, firstBookId);
        Assert.Equal(HttpStatusCode.Created, borrowedResponse.StatusCode);
        var borrowed = await ReadJsonAsync(borrowedResponse);
        var loanId = borrowed.GetProperty("LoanId").GetInt32();

        await MoveLoanIntoPastAsync(loanId, daysLate: 3);

        using var returnedResponse = await ReturnAsync(loanId);
        Assert.Equal(HttpStatusCode.OK, returnedResponse.StatusCode);
        var returned = await ReadJsonAsync(returnedResponse);
        Assert.Equal(1.50m, returned.GetProperty("FineAmount").GetDecimal());

        using var blocked = await BorrowAsync(memberId, secondBookId);
        await AssertErrorAsync(blocked, HttpStatusCode.BadRequest, "Member has unpaid fines.");

        using var paidResponse = await PayFinesAsync(memberId);
        Assert.Equal(HttpStatusCode.OK, paidResponse.StatusCode);
        var paid = await ReadJsonAsync(paidResponse);
        AssertPropertyNames(paid, "MemberId", "AmountPaid");
        Assert.Equal(memberId, paid.GetProperty("MemberId").GetInt32());
        Assert.Equal(1.50m, paid.GetProperty("AmountPaid").GetDecimal());

        var members = await GetJsonAsync("/api/members");
        var member = members.EnumerateArray()
            .Single(entry => entry.GetProperty("MemberId").GetInt32() == memberId);
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());

        using var retried = await BorrowAsync(memberId, secondBookId);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
    }
}
