using System.Net;
using System.Text;
using System.Text.Json;

namespace TheStacks.Clean.Tests.Integration;

[Collection("clean-api")]
public sealed class ApiContractTests(CleanApiFixture fixture)
{
    private HttpClient Client => fixture.Client;

    [Fact]
    public async Task Root_Metadata_And_Health_ReturnTheContractValues()
    {
        var root = await ApiTestHelpers.GetObjectAsync(Client, "/");
        Assert.Equal("clean", root.GetProperty("pattern").GetString());
        Assert.Equal("http://localhost:5080/?pattern=clean", root.GetProperty("hub").GetString());

        var meta = await ApiTestHelpers.GetObjectAsync(Client, "/api/meta");
        Assert.Equal("clean", meta.GetProperty("slug").GetString());
        Assert.Equal("Clean / hexagonal", meta.GetProperty("name").GetString());
        Assert.Equal("Ports and adapters", meta.GetProperty("family").GetString());
        Assert.Equal(5086, meta.GetProperty("port").GetInt32());
        Assert.Equal("The domain at the centre.", meta.GetProperty("tagline").GetString());
        Assert.Equal("StacksClean", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/clean", meta.GetProperty("source").GetString());

        var health = await ApiTestHelpers.GetObjectAsync(Client, "/api/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksClean", health.GetProperty("database").GetString());
        Assert.Equal("clean", health.GetProperty("pattern").GetString());
    }

    [Fact]
    public async Task BorrowHappyPath_Returns201AndTakesTheBookOffTheShelf()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        using var response = await ApiTestHelpers.PostBorrowAsync(Client, memberId, bookId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var loan = await ApiTestHelpers.ReadObjectAsync(response);
        var loanId = loan.GetProperty("LoanId").GetInt32();
        Assert.True(loanId > 0);
        Assert.Equal(memberId, loan.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, loan.GetProperty("BookId").GetInt32());

        var dueText = loan.GetProperty("DueAt").GetString();
        Assert.EndsWith("Z", dueText);
        Assert.InRange(
            loan.GetProperty("DueAt").GetDateTime(),
            DateTime.UtcNow.AddDays(13),
            DateTime.UtcNow.AddDays(15));

        var book = ApiTestHelpers.FindById(
            await ApiTestHelpers.GetArrayAsync(Client, "/api/books"),
            "BookId",
            bookId);
        Assert.False(book.GetProperty("IsAvailable").GetBoolean());

        var memberLoans = await ApiTestHelpers.GetArrayAsync(Client, $"/api/loans?memberId={memberId}");
        var listed = Assert.Single(memberLoans);
        Assert.Equal(loanId, listed.GetProperty("LoanId").GetInt32());
        Assert.Equal(JsonValueKind.Null, listed.GetProperty("ReturnedAt").ValueKind);
        Assert.Equal(memberId, listed.GetProperty("MemberId").GetInt32());
        Assert.Equal(bookId, listed.GetProperty("BookId").GetInt32());
    }

    [Fact]
    public async Task SecondBorrowOfTheSameBook_IsRejected()
    {
        var firstMemberId = await fixture.CreateMemberAsync();
        var secondMemberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        await ApiTestHelpers.BorrowAsync(Client, firstMemberId, bookId);

        using var response = await ApiTestHelpers.PostBorrowAsync(Client, secondMemberId, bookId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Book is already on loan.", await ApiTestHelpers.ReadErrorAsync(response));
        Assert.DoesNotContain("Error", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InactiveMember_IsRejected()
    {
        var memberId = await fixture.CreateMemberAsync(isActive: false);
        var bookId = await fixture.CreateBookAsync();

        using var response = await ApiTestHelpers.PostBorrowAsync(Client, memberId, bookId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Member is inactive.", await ApiTestHelpers.ReadErrorAsync(response));
    }

    [Fact]
    public async Task FourthActiveLoan_IsRejected()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookIds = new List<int>();

        for (var i = 0; i < 4; i++)
        {
            bookIds.Add(await fixture.CreateBookAsync());
        }

        for (var i = 0; i < 3; i++)
        {
            await ApiTestHelpers.BorrowAsync(Client, memberId, bookIds[i]);
        }

        using var response = await ApiTestHelpers.PostBorrowAsync(Client, memberId, bookIds[3]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "Member has reached the active loan limit.",
            await ApiTestHelpers.ReadErrorAsync(response));
    }

    [Fact]
    public async Task UnknownMemberBookAndLoan_AreNotFound()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();

        using (var unknownMember = await ApiTestHelpers.PostBorrowAsync(Client, 999_999, bookId))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownMember.StatusCode);
            Assert.Equal("Member not found.", await ApiTestHelpers.ReadErrorAsync(unknownMember));
        }

        using (var unknownBook = await ApiTestHelpers.PostBorrowAsync(Client, memberId, 999_999))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownBook.StatusCode);
            Assert.Equal("Book not found.", await ApiTestHelpers.ReadErrorAsync(unknownBook));
        }

        using (var unknownLoan = await Client.PostAsync("/api/loans/999999/return", null))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownLoan.StatusCode);
            Assert.Equal("Loan not found.", await ApiTestHelpers.ReadErrorAsync(unknownLoan));
        }

        using (var unknownPayee = await Client.PostAsync("/api/members/999999/pay-fines", null))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknownPayee.StatusCode);
            Assert.Equal("Member not found.", await ApiTestHelpers.ReadErrorAsync(unknownPayee));
        }
    }

    [Fact]
    public async Task MalformedJson_ReturnsTheContractError()
    {
        using var content = new StringContent("{\"memberId\":", Encoding.UTF8, "application/json");
        using var response = await Client.PostAsync("/api/loans", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invalid request body.", await ApiTestHelpers.ReadErrorAsync(response));
    }

    [Fact]
    public async Task SuccessPayloads_UsePascalCasePropertyNames()
    {
        var memberId = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        await ApiTestHelpers.BorrowAsync(Client, memberId, bookId);

        var books = await ApiTestHelpers.GetArrayAsync(Client, "/api/books");
        var book = ApiTestHelpers.FindById(books, "BookId", bookId);
        AssertPropertyNames(
            book,
            "BookId", "Title", "Author", "Isbn", "IsAvailable");

        var members = await ApiTestHelpers.GetArrayAsync(Client, "/api/members");
        var member = ApiTestHelpers.FindById(members, "MemberId", memberId);
        AssertPropertyNames(
            member,
            "MemberId", "FullName", "Email", "IsActive",
            "JoinedAt", "ActiveLoans", "OutstandingFines");

        var loans = await ApiTestHelpers.GetArrayAsync(Client, $"/api/loans?memberId={memberId}");
        var loan = Assert.Single(loans);
        AssertPropertyNames(
            loan,
            "LoanId", "MemberId", "MemberName", "BookId", "BookTitle",
            "BorrowedAt", "DueAt", "ReturnedAt", "FineAmount", "FinePaid",
            "DaysOverdue");
    }

    [Fact]
    public async Task GetLoans_FiltersByMember_AndReturnsEmptyForANewMember()
    {
        var memberWithoutLoans = await fixture.CreateMemberAsync();
        var memberWithLoans = await fixture.CreateMemberAsync();
        var bookId = await fixture.CreateBookAsync();
        var loanId = await ApiTestHelpers.BorrowAsync(Client, memberWithLoans, bookId);

        var empty = await ApiTestHelpers.GetArrayAsync(
            Client,
            $"/api/loans?memberId={memberWithoutLoans}");
        Assert.Empty(empty);

        var filtered = await ApiTestHelpers.GetArrayAsync(
            Client,
            $"/api/loans?memberId={memberWithLoans}");
        var onlyLoan = Assert.Single(filtered);
        Assert.Equal(loanId, onlyLoan.GetProperty("LoanId").GetInt32());

        var all = await ApiTestHelpers.GetArrayAsync(Client, "/api/loans");
        Assert.Contains(all, loan => loan.GetProperty("LoanId").GetInt32() == loanId);
    }

    private static void AssertPropertyNames(JsonElement element, params string[] expected)
    {
        var actual = element
            .EnumerateObject()
            .Select(property => property.Name)
            .ToArray();

        foreach (var name in expected)
        {
            Assert.Contains(name, actual);
        }

        Assert.DoesNotContain(actual, name => name.Length > 0 && char.IsLower(name[0]));
    }
}
