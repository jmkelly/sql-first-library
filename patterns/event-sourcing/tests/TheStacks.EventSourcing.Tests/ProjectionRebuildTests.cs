using System.Text.Json;
using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;

namespace TheStacks.EventSourcing.Tests;

[Collection("database")]
public sealed class ProjectionRebuildTests
{
    private readonly SqliteFixture _fixture;

    public ProjectionRebuildTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task TruncatedProjections_RebuildFromTheEventStream_AndPublicReadsMatch()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var activeBookId = await _fixture.Data.CreateBookAsync();
        var returnedBookId = await _fixture.Data.CreateBookAsync();

        await _fixture.Service.BorrowAsync(memberId, activeBookId);

        var clock = new MutableTimeProvider
        {
            UtcNow = DateTimeOffset.UtcNow.AddDays(-20)
        };
        var fakeClockService = _fixture.CreateService(clock);
        var lateLoan = await fakeClockService.BorrowAsync(memberId, returnedBookId);
        clock.UtcNow = clock.UtcNow.AddDays(20);
        var returned = await fakeClockService.ReturnAsync(lateLoan.LoanId);

        Assert.Equal(6, returned.DaysLate);
        Assert.Equal(3.00m, returned.FineAmount);

        var before = await CapturePublicReadsAsync(memberId, [activeBookId, returnedBookId]);
        var eventCountBefore = await CountEventsAsync();

        await using (var connection = new SqliteConnection(_fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var truncate = connection.CreateCommand();
            truncate.CommandText = """
                DELETE FROM Loans;
                DELETE FROM Books;
                DELETE FROM Members;
                """;
            await truncate.ExecuteNonQueryAsync();
        }

        Assert.Empty(await _fixture.Queries.GetBooksAsync());
        Assert.Empty(await _fixture.Queries.GetMembersAsync());
        Assert.Empty(await _fixture.Queries.GetLoansAsync(null));

        await _fixture.Rebuilder.RebuildAsync();

        var after = await CapturePublicReadsAsync(memberId, [activeBookId, returnedBookId]);

        Assert.Equal(before.Books, after.Books);
        Assert.Equal(before.Member, after.Member);
        Assert.Equal(before.Loans, after.Loans);
        Assert.Equal(eventCountBefore, await CountEventsAsync());

        var booksAfter = await _fixture.Queries.GetBooksAsync();
        Assert.Contains(booksAfter, book => book.Title == "Clean Code");
    }

    private async Task<Snapshot> CapturePublicReadsAsync(int memberId, int[] bookIds)
    {
        var books = (await GetArrayAsync("/api/books"))
            .Where(book => bookIds.Contains(book.GetProperty("BookId").GetInt32()))
            .Select(book => book.GetRawText())
            .OrderBy(json => json, StringComparer.Ordinal)
            .ToArray();

        var member = Assert.Single(
                await GetArrayAsync("/api/members"),
                candidate => candidate.GetProperty("MemberId").GetInt32() == memberId)
            .GetRawText();

        var loans = (await GetArrayAsync($"/api/loans?memberId={memberId}"))
            .Select(loan => loan.GetRawText())
            .OrderBy(json => json, StringComparer.Ordinal)
            .ToArray();

        return new Snapshot(books, member, loans);
    }

    private async Task<JsonElement[]> GetArrayAsync(string path)
    {
        using var response = await _fixture.Client.GetAsync(path);
        Assert.True(response.IsSuccessStatusCode, $"{path} returned {(int)response.StatusCode}.");

        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement
            .EnumerateArray()
            .Select(element => element.Clone())
            .ToArray();
    }

    private async Task<int> CountEventsAsync()
    {
        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Events;";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private sealed record Snapshot(string[] Books, string Member, string[] Loans);
}
