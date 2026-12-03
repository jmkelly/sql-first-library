using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Events;

namespace TheStacks.EventSourcing.Tests;

[Collection("database")]
public sealed class EventStoreTests
{
    private readonly SqliteFixture _fixture;

    public EventStoreTests(SqliteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Append_WithStaleExpectedVersion_ThrowsConcurrencyException()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var streamId = StreamIds.Member(memberId);
        var existing = await _fixture.EventStore.ReadStreamAsync(streamId);
        Assert.Single(existing);

        await using var connection = new SqliteConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction(deferred: false);

        var duplicate = new MemberRegistered(
            memberId,
            "Conflicting Member",
            $"{Guid.NewGuid():N}@test.local",
            true,
            DateTime.UtcNow);

        var exception = await Assert.ThrowsAsync<ConcurrencyException>(
            () => _fixture.EventStore.AppendAsync(
                connection,
                transaction,
                streamId,
                expectedVersion: 0,
                duplicate,
                DateTime.UtcNow));

        await transaction.RollbackAsync();

        Assert.Equal("The event stream was modified concurrently.", exception.Message);
        Assert.Single(await _fixture.EventStore.ReadStreamAsync(streamId));
    }

    [Fact]
    public async Task Borrow_StoresOneLoanBorrowedEventAtVersionOne()
    {
        var memberId = await _fixture.Data.CreateMemberAsync();
        var bookId = await _fixture.Data.CreateBookAsync();
        var borrowed = await _fixture.Service.BorrowAsync(memberId, bookId);

        var stored = await _fixture.EventStore.ReadStreamAsync(StreamIds.Loan(borrowed.LoanId));

        var libraryEvent = Assert.Single(stored);
        Assert.Equal(1, libraryEvent.StreamVersion);
        Assert.Equal(LibraryEventTypes.LoanBorrowed, libraryEvent.EventType);
        Assert.Contains("\"$type\":\"LoanBorrowed\"", libraryEvent.Payload);
        Assert.Contains("\"MemberId\"", libraryEvent.Payload);
        Assert.IsType<LoanBorrowed>(libraryEvent.Deserialize());
    }

    [Fact]
    public void EventSerializer_UsesAStableTypeDiscriminator()
    {
        var returned = new LoanReturned(
            new DateTime(2026, 1, 20, 12, 0, 0, DateTimeKind.Utc),
            5,
            2.50m);

        var payload = EventSerializer.Serialize(returned);

        Assert.StartsWith("{\"$type\":\"LoanReturned\"", payload);
        Assert.Contains("\"DaysLate\":5", payload);
        Assert.Contains("\"FineAmount\":2.50", payload);

        var roundTrip = Assert.IsType<LoanReturned>(
            EventSerializer.Deserialize(LibraryEventTypes.LoanReturned, payload));
        Assert.Equal(returned, roundTrip);
    }
}
