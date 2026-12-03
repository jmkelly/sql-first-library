using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence;

/// <summary>
/// EF Core unit of work. Every write transaction is opened with SQLite's
/// BEGIN IMMEDIATE (deferred: false), so the writer lock is held before the
/// use case reads. Two concurrent borrows for one book cannot both see it as
/// available; the second waits, then observes the first loan.
/// </summary>
public sealed class EfUnitOfWork(LibraryDbContext db) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicateActiveLoan(ex))
        {
            // The partial unique index is the last line of defence. Translate
            // the storage failure into the same contract error the use case
            // would have produced after seeing an unavailable book.
            throw new RuleViolationException("Book is already on loan.");
        }
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        var connection = (SqliteConnection)db.Database.GetDbConnection();

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        // deferred: false issues BEGIN IMMEDIATE; the write lock is acquired now.
        var transaction = connection.BeginTransaction(IsolationLevel.Serializable, deferred: false);
        var contextTransaction = db.Database.UseTransaction(transaction)
            ?? throw new InvalidOperationException("Could not enlist the SQLite transaction.");

        return new SqliteUnitOfWorkTransaction(contextTransaction, transaction);
    }

    private static bool IsDuplicateActiveLoan(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite
        && sqlite.SqliteExtendedErrorCode == 2067
        && sqlite.Message.Contains("Loans.BookId", StringComparison.OrdinalIgnoreCase);

    private sealed class SqliteUnitOfWorkTransaction(
        IDbContextTransaction contextTransaction,
        SqliteTransaction transaction) : IUnitOfWorkTransaction
    {
        private bool _completed;

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await contextTransaction.CommitAsync(cancellationToken);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            if (_completed)
            {
                return;
            }

            await contextTransaction.RollbackAsync(cancellationToken);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                try
                {
                    await contextTransaction.RollbackAsync();
                }
                catch
                {
                    // The connection may already be gone; disposal is best effort.
                }
            }

            await contextTransaction.DisposeAsync();
            await transaction.DisposeAsync();
        }
    }
}
