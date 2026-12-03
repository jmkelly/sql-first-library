using System.Globalization;
using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;
using TheStacks.EventSourcing.Infrastructure.Projections;

namespace TheStacks.EventSourcing.Infrastructure.Application;

public sealed record BorrowResult(int LoanId, int MemberId, int BookId, DateTime DueAt);

public sealed record ReturnResult(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);

public sealed record PayFinesResult(int MemberId, decimal AmountPaid);

/// <summary>
/// Write-side application service. Every command takes a BEGIN IMMEDIATE
/// transaction, checks eligibility against the transactionally current
/// projection, and appends to the loan's event stream. Returns and fine
/// payments rehydrate the aggregate from its stream before deciding.
/// </summary>
public sealed class LibraryService
{
    private const int MaxAttempts = 3;

    private readonly DatabaseConnection _database;
    private readonly EventStore _eventStore;
    private readonly EventProjector _projector;
    private readonly TimeProvider _clock;
    private readonly LibrarySettings _settings;

    public LibraryService(
        DatabaseConnection database,
        EventStore eventStore,
        EventProjector projector,
        TimeProvider clock,
        LibrarySettings settings)
    {
        _database = database;
        _eventStore = eventStore;
        _projector = projector;
        _clock = clock;
        _settings = settings;
    }

    public async Task<BorrowResult> BorrowAsync(
        int memberId,
        int bookId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = connection.BeginTransaction(deferred: false);

        var member = await ReadMemberAsync(connection, transaction, memberId, cancellationToken)
            ?? throw new MemberNotFoundException();

        if (!member.IsActive)
        {
            throw new MemberInactiveException();
        }

        var book = await ReadBookAsync(connection, transaction, bookId, cancellationToken)
            ?? throw new BookNotFoundException();

        var activeLoans = await CountActiveLoansAsync(connection, transaction, memberId, cancellationToken);
        var outstandingFines = await OutstandingFinesAsync(connection, transaction, memberId, cancellationToken);
        LendingPolicy.EnsureCanBorrow(member, book, activeLoans, outstandingFines, _settings);

        var now = UtcNow();
        var loanId = await AggregateIdAllocator.NextAsync(connection, transaction, "loan", cancellationToken);
        var loan = Loan.Borrow(
            new LoanId(loanId),
            new MemberId(memberId),
            new BookId(bookId),
            now,
            _settings.LoanPeriodDays);

        var borrowed = (LoanBorrowed)loan.UncommittedEvents.Single();
        var streamId = StreamIds.Loan(loanId);

        await _eventStore.AppendAsync(
            connection,
            transaction,
            streamId,
            expectedVersion: 0,
            borrowed,
            now,
            cancellationToken);

        await _projector.ApplyAsync(connection, transaction, streamId, borrowed, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new BorrowResult(loanId, memberId, bookId, loan.DueAt);
    }

    public async Task<ReturnResult> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        var streamId = StreamIds.Loan(loanId);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var connection = _database.Create();
                await connection.OpenAsync(cancellationToken);
                await using var transaction = connection.BeginTransaction(deferred: false);

                var storedEvents = await _eventStore.ReadStreamAsync(
                    connection,
                    transaction,
                    streamId,
                    cancellationToken);

                if (storedEvents.Count == 0)
                {
                    throw new LoanNotFoundException();
                }

                var loan = Loan.Rehydrate(
                    new LoanId(loanId),
                    storedEvents.Select(stored => stored.Deserialize()));

                var expectedVersion = loan.Version;
                var now = UtcNow();
                var returned = loan.Return(now, _settings.DailyFineRate);

                await _eventStore.AppendAsync(
                    connection,
                    transaction,
                    streamId,
                    expectedVersion,
                    returned,
                    now,
                    cancellationToken);

                await _projector.ApplyAsync(connection, transaction, streamId, returned, cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return new ReturnResult(
                    loanId,
                    returned.DaysLate,
                    returned.FineAmount,
                    returned.ReturnedAt);
            }
            catch (ConcurrencyException) when (attempt < MaxAttempts)
            {
                // Another writer appended first; rehydrate and re-evaluate.
            }
        }
    }

    public async Task<PayFinesResult> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var connection = _database.Create();
                await connection.OpenAsync(cancellationToken);
                await using var transaction = connection.BeginTransaction(deferred: false);

                _ = await ReadMemberAsync(connection, transaction, memberId, cancellationToken)
                    ?? throw new MemberNotFoundException();

                var unpaidLoanIds = await ReadUnpaidLoanIdsAsync(
                    connection,
                    transaction,
                    memberId,
                    cancellationToken);

                var totalPaid = 0m;
                var now = UtcNow();

                foreach (var loanId in unpaidLoanIds)
                {
                    var streamId = StreamIds.Loan(loanId);
                    var storedEvents = await _eventStore.ReadStreamAsync(
                        connection,
                        transaction,
                        streamId,
                        cancellationToken);

                    var loan = Loan.Rehydrate(
                        new LoanId(loanId),
                        storedEvents.Select(stored => stored.Deserialize()));

                    if (!loan.IsReturned || loan.FinePaid || loan.FineAmount.Amount <= 0m)
                    {
                        continue;
                    }

                    var expectedVersion = loan.Version;
                    var paid = loan.PayFine(now);

                    await _eventStore.AppendAsync(
                        connection,
                        transaction,
                        streamId,
                        expectedVersion,
                        paid,
                        now,
                        cancellationToken);

                    await _projector.ApplyAsync(connection, transaction, streamId, paid, cancellationToken);
                    totalPaid += loan.FineAmount.Amount;
                }

                await transaction.CommitAsync(cancellationToken);
                return new PayFinesResult(memberId, totalPaid);
            }
            catch (ConcurrencyException) when (attempt < MaxAttempts)
            {
                // The member's loans changed under us; retry the whole payment.
            }
        }
    }

    private DateTime UtcNow()
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        // SQLite stores millisecond ISO text. Normalising here keeps the event
        // payload and the projected row identical.
        return new DateTime(
            now.Ticks - (now.Ticks % TimeSpan.TicksPerMillisecond),
            DateTimeKind.Utc);
    }

    private static async Task<MemberSnapshot?> ReadMemberAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT MemberId, FullName, Email, IsActive, JoinedAt
            FROM Members
            WHERE MemberId = $MemberId;
            """;
        command.Parameters.AddWithValue("$MemberId", memberId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new MemberSnapshot(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetBoolean(3),
            SqliteTime.Parse(reader.GetString(4)));
    }

    private static async Task<BookSnapshot?> ReadBookAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int bookId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT BookId, Title, Author, Isbn, IsAvailable
            FROM Books
            WHERE BookId = $BookId;
            """;
        command.Parameters.AddWithValue("$BookId", bookId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new BookSnapshot(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetBoolean(4));
    }

    private static async Task<int> CountActiveLoansAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT COUNT(*)
            FROM Loans
            WHERE MemberId = $MemberId
              AND ReturnedAt IS NULL;
            """;
        command.Parameters.AddWithValue("$MemberId", memberId);

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<Money> OutstandingFinesAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT FineAmount
            FROM Loans
            WHERE MemberId = $MemberId
              AND ReturnedAt IS NOT NULL
              AND FinePaid = 0;
            """;
        command.Parameters.AddWithValue("$MemberId", memberId);

        var total = 0m;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            total += decimal.Parse(reader.GetString(0), CultureInfo.InvariantCulture);
        }

        return new Money(total);
    }

    private static async Task<IReadOnlyList<int>> ReadUnpaidLoanIdsAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        int memberId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT LoanId
            FROM Loans
            WHERE MemberId = $MemberId
              AND ReturnedAt IS NOT NULL
              AND FinePaid = 0
              AND CAST(FineAmount AS REAL) > 0
            ORDER BY LoanId;
            """;
        command.Parameters.AddWithValue("$MemberId", memberId);

        var loanIds = new List<int>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            loanIds.Add(reader.GetInt32(0));
        }

        return loanIds;
    }
}
