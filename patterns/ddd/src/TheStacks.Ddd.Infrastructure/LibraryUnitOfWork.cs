using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure;

/// <summary>
/// One transaction per use case. Microsoft.Data.Sqlite starts a serializable
/// transaction with BEGIN IMMEDIATE, so concurrent borrows serialize on the
/// database write lock; the filtered unique index is the final backstop.
/// Domain events are dispatched only after the commit.
/// </summary>
public sealed class LibraryUnitOfWork(
    StacksDddDbContext db,
    IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task<T> ExecuteAsync<T>(
        Func<ITransactionContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var committed = false;

        try
        {
            var result = await operation(new SqlTransactionContext(db), cancellationToken);

            var aggregates = db.ChangeTracker
                .Entries<AggregateRoot>()
                .Select(entry => entry.Entity)
                .Distinct()
                .ToList();

            await db.SaveChangesAsync(cancellationToken);

            var domainEvents = aggregates
                .SelectMany(aggregate => aggregate.DomainEvents)
                .ToList();

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            foreach (var aggregate in aggregates)
            {
                aggregate.ClearDomainEvents();
            }

            await dispatcher.DispatchAsync(domainEvents, cancellationToken);

            return result;
        }
        catch (DbUpdateException ex) when (!committed && IsActiveLoanConflict(ex))
        {
            await RollbackQuietlyAsync(transaction);
            throw new BookAlreadyOnLoanException();
        }
        catch
        {
            if (!committed)
            {
                await RollbackQuietlyAsync(transaction);
            }

            throw;
        }
    }

    private static bool IsActiveLoanConflict(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;

        return message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
            && (message.Contains("Loans.BookId", StringComparison.OrdinalIgnoreCase)
                || message.Contains("UX_Loans_ActiveBook", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task RollbackQuietlyAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch
        {
            // The connection may already be gone; the original failure is the useful one.
        }
    }
}

internal sealed class SqlTransactionContext(StacksDddDbContext db) : ITransactionContext
{
    // SQLite has one writer at a time and the unit of work already opened a
    // BEGIN IMMEDIATE transaction. These statements still touch the aggregate
    // rows so the intent is visible in the command log.
    public Task LockMemberAsync(MemberId memberId, CancellationToken cancellationToken = default) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM Members WHERE MemberId = {memberId.Value}",
            cancellationToken);

    public Task LockBookAsync(BookId bookId, CancellationToken cancellationToken = default) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM Books WHERE BookId = {bookId.Value}",
            cancellationToken);

    public Task LockLoanAsync(LoanId loanId, CancellationToken cancellationToken = default) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM Loans WHERE LoanId = {loanId.Value}",
            cancellationToken);
}
