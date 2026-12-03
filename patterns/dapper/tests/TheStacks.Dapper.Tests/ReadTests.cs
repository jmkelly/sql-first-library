using System.Text.Json;

namespace TheStacks.Dapper.Tests;

[Collection("dapper-database")]
public sealed class ReadTests : ApiTestBase
{
    public ReadTests(DapperApiFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task Loans_FilterByMember_AndReturnEmptyForMemberWithoutLoans()
    {
        var firstMemberId = await CreateMemberAsync();
        var secondMemberId = await CreateMemberAsync();
        var memberWithoutLoansId = await CreateMemberAsync();
        var firstBookId = await CreateBookAsync();
        var secondBookId = await CreateBookAsync();

        var firstLoanId = await BorrowedLoanIdAsync(await BorrowAsync(firstMemberId, firstBookId));
        var secondLoanId = await BorrowedLoanIdAsync(await BorrowAsync(secondMemberId, secondBookId));

        var firstLoans = ReadArray(await GetJsonAsync($"/api/loans?memberId={firstMemberId}"));
        var firstLoan = Assert.Single(firstLoans);
        Assert.Equal(firstLoanId, firstLoan.GetProperty("LoanId").GetInt32());
        Assert.Equal(firstMemberId, firstLoan.GetProperty("MemberId").GetInt32());

        var secondLoans = ReadArray(await GetJsonAsync($"/api/loans?memberId={secondMemberId}"));
        var secondLoan = Assert.Single(secondLoans);
        Assert.Equal(secondLoanId, secondLoan.GetProperty("LoanId").GetInt32());
        Assert.Equal(secondMemberId, secondLoan.GetProperty("MemberId").GetInt32());

        var allLoans = ReadArray(await GetJsonAsync("/api/loans"));
        Assert.Contains(allLoans, loan => loan.GetProperty("LoanId").GetInt32() == firstLoanId);
        Assert.Contains(allLoans, loan => loan.GetProperty("LoanId").GetInt32() == secondLoanId);

        var none = await GetJsonAsync($"/api/loans?memberId={memberWithoutLoansId}");
        Assert.Equal(JsonValueKind.Array, none.ValueKind);
        Assert.Equal(0, none.GetArrayLength());
    }

    [Fact]
    public async Task JsonPropertyNames_ArePascalCase()
    {
        var memberId = await CreateMemberAsync();
        var bookId = await CreateBookAsync();
        var loanId = await BorrowedLoanIdAsync(await BorrowAsync(memberId, bookId));

        var book = Assert.Single(
            ReadArray(await GetJsonAsync("/api/books")),
            item => item.GetProperty("BookId").GetInt32() == bookId);
        AssertHasProperties(book, "BookId", "Title", "Author", "Isbn", "IsAvailable");
        AssertMissingProperties(book, "bookId", "title", "isAvailable");

        var member = Assert.Single(
            ReadArray(await GetJsonAsync("/api/members")),
            item => item.GetProperty("MemberId").GetInt32() == memberId);
        AssertHasProperties(
            member,
            "MemberId",
            "FullName",
            "Email",
            "IsActive",
            "JoinedAt",
            "ActiveLoans",
            "OutstandingFines");
        AssertMissingProperties(member, "memberId", "fullName", "activeLoans", "outstandingFines");
        Assert.Equal(1, member.GetProperty("ActiveLoans").GetInt32());
        Assert.Equal(0m, member.GetProperty("OutstandingFines").GetDecimal());
        Assert.NotEqual(JsonValueKind.Null, member.GetProperty("JoinedAt").ValueKind);

        var loan = Assert.Single(
            ReadArray(await GetJsonAsync($"/api/loans?memberId={memberId}")),
            item => item.GetProperty("LoanId").GetInt32() == loanId);
        AssertHasProperties(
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
        AssertMissingProperties(loan, "loanId", "memberName", "bookTitle", "daysOverdue");
        Assert.Equal(JsonValueKind.Null, loan.GetProperty("ReturnedAt").ValueKind);
    }

    [Fact]
    public async Task Bootstrap_SeedsTheSharedCatalogueAndMembers()
    {
        var books = ReadArray(await GetJsonAsync("/api/books"));

        var expectedBooks = new (string Title, string Author, string Isbn)[]
        {
            ("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224"),
            ("Designing Data-Intensive Applications", "Martin Kleppmann", "978-1449373320"),
            ("Clean Code", "Robert C. Martin", "978-0132350884"),
            ("The Mythical Man-Month", "Frederick P. Brooks Jr.", "978-0201835953"),
            ("Refactoring", "Martin Fowler", "978-0134757599"),
            ("Working Effectively with Legacy Code", "Michael C. Feathers", "978-0131177055"),
            ("Domain-Driven Design", "Eric Evans", "978-0321125217"),
            ("SQL Server Query Tuning and Optimization", "Benjamin Nevarez", "978-1803242620")
        };

        foreach (var expected in expectedBooks)
        {
            var seed = Assert.Single(
                books,
                book => book.GetProperty("Isbn").GetString() == expected.Isbn);

            Assert.Equal(expected.Title, seed.GetProperty("Title").GetString());
            Assert.Equal(expected.Author, seed.GetProperty("Author").GetString());
        }

        var members = ReadArray(await GetJsonAsync("/api/members"));

        Assert.True(Assert.Single(
            members,
            member => member.GetProperty("Email").GetString() == "ada@example.com")
            .GetProperty("IsActive").GetBoolean());

        Assert.True(Assert.Single(
            members,
            member => member.GetProperty("Email").GetString() == "grace@example.com")
            .GetProperty("IsActive").GetBoolean());

        Assert.False(Assert.Single(
            members,
            member => member.GetProperty("Email").GetString() == "alan@example.com")
            .GetProperty("IsActive").GetBoolean());
    }

    private static void AssertHasProperties(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.True(element.TryGetProperty(name, out _), $"Missing JSON property '{name}'.");
        }
    }

    private static void AssertMissingProperties(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.False(element.TryGetProperty(name, out _), $"Unexpected camelCase property '{name}'.");
        }
    }
}
