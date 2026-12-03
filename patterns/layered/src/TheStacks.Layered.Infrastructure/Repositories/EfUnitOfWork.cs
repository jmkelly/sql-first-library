using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Application.Exceptions;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Infrastructure.Repositories;

/// <summary>
/// SQLite unit of work. Write use cases take an immediate transaction
/// (BEGIN IMMEDIATE), which acquires the database write lock before any rule
/// checks, so concurrent borrows serialize. The filtered unique index on
/// active loans is the final concurrency backstop.
/// </summary>
public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly LibraryDbContext _db;

    public EfUnitOfWork(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        // Open the connection explicitly so the immediate transaction and all
        // subsequent EF commands share the same SQLite connection.
        await _db.Database.OpenConnectionAsync(cancellationToken);

        var connection = (SqliteConnection)_db.Database.GetDbConnection();
        var transaction = connection.BeginTransaction(
            IsolationLevel.Serializable,
            deferred: false);

        await _db.Database.UseTransactionAsync(transaction, cancellationToken);

        return new SqliteUnitOfWorkTransaction(transaction);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsActiveLoanConflict(exception))
        {
            // A racing request slipped past the availability check. SQLite
            // refused the second active loan; report the contract's rule error.
            throw new BusinessRuleException(LibraryMessages.BookAlreadyOnLoan);
        }
    }

    private static bool IsActiveLoanConflict(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqliteException
        && sqliteException.SqliteErrorCode == 19
        && sqliteException.Message.Contains(
            "Loans.BookId",
            StringComparison.OrdinalIgnoreCase);

    private sealed class SqliteUnitOfWorkTransaction : IUnitOfWorkTransaction
    {
        private readonly SqliteTransaction _transaction;
        private bool _completed;

        public SqliteUnitOfWorkTransaction(SqliteTransaction transaction)
        {
            _transaction = transaction;
        }

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await _transaction.CommitAsync(cancellationToken);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            if (_completed)
            {
                return;
            }

            await _transaction.RollbackAsync(cancellationToken);
            _completed = true;
        }

        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }
}
