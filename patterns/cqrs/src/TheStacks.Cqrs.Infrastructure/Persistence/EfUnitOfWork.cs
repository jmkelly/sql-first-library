using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Infrastructure.Persistence;

/// <summary>
/// Commands run inside <c>BEGIN IMMEDIATE</c>. SQLite has one writer at a time, so
/// taking the write lock before the first read serializes the eligibility checks,
/// the active-loan count and the insert. The partial unique index on active loans
/// remains the database backstop.
/// </summary>
public sealed class EfUnitOfWork(LibraryWriteDbContext db) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);

        var connection = (SqliteConnection)db.Database.GetDbConnection();

        // deferred: false is Microsoft.Data.Sqlite's BEGIN IMMEDIATE. The handler
        // holds the write lock until CommitAsync or disposal.
        var transaction = connection.BeginTransaction(deferred: false);
        await db.Database.UseTransactionAsync(transaction, cancellationToken);

        return new SqliteUnitOfWorkTransaction(db, transaction);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsActiveLoanConflict(exception))
        {
            throw new DomainRuleException("Book is already on loan.");
        }
    }

    private static bool IsActiveLoanConflict(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite
                && sqlite.SqliteErrorCode == 19
                && sqlite.Message.Contains("UX_Loans_ActiveBook", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class SqliteUnitOfWorkTransaction(
        LibraryWriteDbContext db,
        SqliteTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken = default)
            => transaction.CommitAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await db.Database.CloseConnectionAsync();
        }
    }
}
