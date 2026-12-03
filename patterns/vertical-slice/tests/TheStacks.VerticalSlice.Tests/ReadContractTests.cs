using System.Net;
using System.Text;
using System.Text.Json;

namespace TheStacks.VerticalSlice.Tests;

[Collection("api")]
public sealed class ReadContractTests : ContractTestBase
{
    public ReadContractTests(ApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task MetadataAndHealth_MatchContract()
    {
        var root = await GetJsonAsync("/");
        AssertPropertyNames(root, "pattern", "hub");
        Assert.Equal("vertical-slice", root.GetProperty("pattern").GetString());
        Assert.Equal(
            "http://localhost:5080/?pattern=vertical-slice",
            root.GetProperty("hub").GetString());

        var meta = await GetJsonAsync("/api/meta");
        AssertPropertyNames(
            meta,
            "slug",
            "name",
            "family",
            "port",
            "tagline",
            "database",
            "source");
        Assert.Equal("vertical-slice", meta.GetProperty("slug").GetString());
        Assert.Equal("Vertical slice", meta.GetProperty("name").GetString());
        Assert.Equal("Feature folders", meta.GetProperty("family").GetString());
        Assert.Equal(5085, meta.GetProperty("port").GetInt32());
        Assert.Equal("StacksVerticalSlice", meta.GetProperty("database").GetString());
        Assert.Equal("patterns/vertical-slice", meta.GetProperty("source").GetString());

        var health = await GetJsonAsync("/api/health");
        AssertPropertyNames(health, "status", "database", "pattern");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal("StacksVerticalSlice", health.GetProperty("database").GetString());
        Assert.Equal("vertical-slice", health.GetProperty("pattern").GetString());
    }

    [Fact]
    public async Task SeedData_MatchesContract()
    {
        var expectedBooks = new Dictionary<string, string>
        {
            ["The Pragmatic Programmer"] = "978-0201616224",
            ["Designing Data-Intensive Applications"] = "978-1449373320",
            ["Clean Code"] = "978-0132350884",
            ["The Mythical Man-Month"] = "978-0201835953",
            ["Refactoring"] = "978-0134757599",
            ["Working Effectively with Legacy Code"] = "978-0131177055",
            ["Domain-Driven Design"] = "978-0321125217",
            ["SQL Server Query Tuning and Optimization"] = "978-1803242620"
        };

        var books = await GetJsonAsync("/api/books");
        foreach (var (title, isbn) in expectedBooks)
        {
            var book = Assert.Single(
                books.EnumerateArray(),
                entry => entry.GetProperty("Title").GetString() == title);
            Assert.Equal(isbn, book.GetProperty("Isbn").GetString());
        }

        var members = await GetJsonAsync("/api/members");
        var ada = Assert.Single(
            members.EnumerateArray(),
            entry => entry.GetProperty("Email").GetString() == "ada@example.com");
        Assert.Equal("Ada Lovelace", ada.GetProperty("FullName").GetString());
        Assert.True(ada.GetProperty("IsActive").GetBoolean());

        var grace = Assert.Single(
            members.EnumerateArray(),
            entry => entry.GetProperty("Email").GetString() == "grace@example.com");
        Assert.Equal("Grace Hopper", grace.GetProperty("FullName").GetString());
        Assert.True(grace.GetProperty("IsActive").GetBoolean());

        var alan = Assert.Single(
            members.EnumerateArray(),
            entry => entry.GetProperty("Email").GetString() == "alan@example.com");
        Assert.Equal("Alan Turing", alan.GetProperty("FullName").GetString());
        Assert.False(alan.GetProperty("IsActive").GetBoolean());
    }

    [Fact]
    public async Task JsonPropertyNames_ArePascalCase()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();

        using var borrowedResponse = await BorrowAsync(memberId, bookId);
        Assert.Equal(HttpStatusCode.Created, borrowedResponse.StatusCode);

        var books = await GetJsonAsync("/api/books");
        AssertPropertyNames(
            books.EnumerateArray().First(),
            "BookId",
            "Title",
            "Author",
            "Isbn",
            "IsAvailable");

        var members = await GetJsonAsync("/api/members");
        var member = members.EnumerateArray()
            .Single(entry => entry.GetProperty("MemberId").GetInt32() == memberId);
        AssertPropertyNames(
            member,
            "MemberId",
            "FullName",
            "Email",
            "IsActive",
            "JoinedAt",
            "ActiveLoans",
            "OutstandingFines");
        Assert.EndsWith("Z", member.GetProperty("JoinedAt").GetString()!);

        var loans = await GetJsonAsync($"/api/loans?memberId={memberId}");
        var loan = Assert.Single(loans.EnumerateArray());
        AssertPropertyNames(
            loan,
            "LoanId",
            "MemberId",
            "MemberName",
            "BookId",
            "BookTitle",
            "BorrowedAt",
            "DueAt",
            "ReturnedAt",
            "FineAmount",
            "FinePaid",
            "DaysOverdue");
        Assert.EndsWith("Z", loan.GetProperty("BorrowedAt").GetString()!);
        Assert.EndsWith("Z", loan.GetProperty("DueAt").GetString()!);
    }

    [Fact]
    public async Task GetLoans_FiltersByMemberAndReturnsEmptyArray()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var memberWithNoLoans = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        using var firstResponse = await BorrowAsync(firstMemberId, firstBookId);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstLoan = await ReadJsonAsync(firstResponse);

        using var secondResponse = await BorrowAsync(secondMemberId, secondBookId);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var secondLoan = await ReadJsonAsync(secondResponse);

        var firstLoans = await GetJsonAsync($"/api/loans?memberId={firstMemberId}");
        var firstOnly = Assert.Single(firstLoans.EnumerateArray());
        Assert.Equal(firstLoan.GetProperty("LoanId").GetInt32(), firstOnly.GetProperty("LoanId").GetInt32());

        var secondLoans = await GetJsonAsync($"/api/loans?memberId={secondMemberId}");
        var secondOnly = Assert.Single(secondLoans.EnumerateArray());
        Assert.Equal(secondLoan.GetProperty("LoanId").GetInt32(), secondOnly.GetProperty("LoanId").GetInt32());

        var empty = await GetJsonAsync($"/api/loans?memberId={memberWithNoLoans}");
        Assert.Equal(JsonValueKind.Array, empty.ValueKind);
        Assert.Equal(0, empty.GetArrayLength());

        var all = await GetJsonAsync("/api/loans");
        var loanIds = all.EnumerateArray()
            .Select(entry => entry.GetProperty("LoanId").GetInt32())
            .ToHashSet();
        Assert.Contains(firstLoan.GetProperty("LoanId").GetInt32(), loanIds);
        Assert.Contains(secondLoan.GetProperty("LoanId").GetInt32(), loanIds);
    }

    [Fact]
    public async Task MalformedJson_Returns400()
    {
        using var content = new StringContent(
            """{ "memberId": 1, "bookId": """,
            Encoding.UTF8,
            "application/json");

        using var response = await Client.PostAsync("/api/loans", content);

        await AssertErrorAsync(
            response,
            HttpStatusCode.BadRequest,
            "Invalid request body.");
    }
}
