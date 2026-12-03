using System.Net;
using System.Text.Json;

namespace TheStacks.Dapper.Tests;

[Collection("dapper-database")]
public sealed class BorrowTests : ApiTestBase
{
    public BorrowTests(DapperApiFixture fixture)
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
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        var body = await ReadJsonAsync(response);
        var loanId = body.GetProperty("LoanId").GetInt32();

        Assert.True(loanId > 0);
        Assert.Equal(memberId, body.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, body.GetProperty("BookId").GetInt32());
        Assert.Equal(4, body.EnumerateObject().Count());

        var dueAt = body.GetProperty("DueAt").GetDateTime();
        Assert.InRange(dueAt, DateTime.UtcNow.AddDays(13), DateTime.UtcNow.AddDays(15));

        var books = ReadArray(await GetJsonAsync("/api/books"));
        var book = Assert.Single(books, item => item.GetProperty("BookId").GetInt32() == bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var loans = ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}"));
        var loan = Assert.Single(loans);

        Assert.Equal(loanId, loan.GetProperty("LoanId").GetInt32());
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(0m, loan.GetProperty("FineAmount").GetDecimal());
        Assert.False(loan.GetProperty("FinePaid").GetBoolean());
        Assert.Equal(0, loan.GetProperty("DaysOverdue").GetInt32());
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

        var books = ReadArray(await GetJsonAsync("/api/books"));
        var book = Assert.Single(books, item => item.GetProperty("BookId").GetInt32() == bookId);
        Assert.True(book.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task FourthActiveLoan_Returns400()
    {
        var memberId = await CreateMemberAsync();
        var bookIds = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            bookIds.Add(await CreateBookAsync());
        }

        for (var i = 0; i < 3; i++)
        {
            using var borrow = await BorrowAsync(memberId, bookIds[i]);
            Assert.Equal(HttpStatusCode.Created, borrow.StatusCode);
        }

        using var fourth = await BorrowAsync(memberId, bookIds[3]);
        await AssertErrorAsync(fourth, HttpStatusCode.BadRequest, "Member has reached the active loan limit.");

        var books = ReadArray(await GetJsonAsync("/api/books"));
        var fourthBook = Assert.Single(books, item => item.GetProperty("BookId").GetInt32() == bookIds[3]);
        Assert.True(fourthBook.GetProperty("IsAvailable").GetBoolean());
    }

    [Fact]
    public async Task ConcurrentBorrowsOfSameBook_OnlyOneWins()
    {
        var bookId = await CreateBookAsync();
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();

        var responses = await Task.WhenAll(
            BorrowAsync(firstMemberId, bookId),
            BorrowAsync(secondMemberId, bookId));

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));

            var rejected = Assert.Single(
                responses,
                response => response.StatusCode == HttpStatusCode.BadRequest);

            await AssertErrorAsync(rejected, HttpStatusCode.BadRequest, "Book is already on loan.");
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }
}
