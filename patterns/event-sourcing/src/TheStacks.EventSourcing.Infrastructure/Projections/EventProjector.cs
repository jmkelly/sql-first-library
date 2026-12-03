using System.Globalization;
using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Domain.Events;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;

namespace TheStacks.EventSourcing.Infrastructure.Projections;

/// <summary>
/// Applies domain events to the disposable read tables. The caller supplies the
/// same SQLite connection and BEGIN IMMEDIATE transaction as the event append,
/// so the log and the projection commit or roll back together.
/// </summary>
public sealed class EventProjector
{
    public async Task ApplyAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        LibraryEvent libraryEvent,
        CancellationToken cancellationToken = default)
    {
        switch (libraryEvent)
        {
            case BookAdded added:
                await ApplyBookAddedAsync(connection, transaction, added, cancellationToken);
                break;

            case MemberRegistered registered:
                await ApplyMemberRegisteredAsync(connection, transaction, registered, cancellationToken);
                break;

            case LoanBorrowed borrowed:
                await ApplyLoanBorrowedAsync(connection, transaction, streamId, borrowed, cancellationToken);
                break;

            case LoanReturned returned:
                await ApplyLoanReturnedAsync(connection, transaction, streamId, returned, cancellationToken);
                break;

            case LoanFinePaid paid:
                await ApplyLoanFinePaidAsync(connection, transaction, streamId, paid, cancellationToken);
                break;

            default:
                throw new InvalidOperationException(
                    $"No projection exists for event type '{libraryEvent.GetType().Name}'.");
        }
    }

    private static async Task ApplyBookAddedAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        BookAdded added,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Books (BookId, Title, Author, Isbn, IsAvailable)
            VALUES ($BookId, $Title, $Author, $Isbn, 1);
            """;
        command.Parameters.AddWithValue("$BookId", added.BookId);
        command.Parameters.AddWithValue("$Title", added.Title);
        command.Parameters.AddWithValue("$Author", added.Author);
        command.Parameters.AddWithValue("$Isbn", added.Isbn);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ApplyMemberRegisteredAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        MemberRegistered registered,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Members (MemberId, FullName, Email, IsActive, JoinedAt)
            VALUES ($MemberId, $FullName, $Email, $IsActive, $JoinedAt);
            """;
        command.Parameters.AddWithValue("$MemberId", registered.MemberId);
        command.Parameters.AddWithValue("$FullName", registered.FullName);
        command.Parameters.AddWithValue("$Email", registered.Email);
        command.Parameters.AddWithValue("$IsActive", registered.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("$JoinedAt", SqliteTime.Format(registered.JoinedAt));

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ApplyLoanBorrowedAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        LoanBorrowed borrowed,
        CancellationToken cancellationToken)
    {
        var loanId = StreamIds.ParseLoanId(streamId);

        await using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO Loans
                    (LoanId, MemberId, BookId, BorrowedAt, DueAt, DaysLate, FineAmount, FinePaid)
                VALUES
                    ($LoanId, $MemberId, $BookId, $BorrowedAt, $DueAt, 0, '0.00', 0);
                """;
            insert.Parameters.AddWithValue("$LoanId", loanId);
            insert.Parameters.AddWithValue("$MemberId", borrowed.MemberId);
            insert.Parameters.AddWithValue("$BookId", borrowed.BookId);
            insert.Parameters.AddWithValue("$BorrowedAt", SqliteTime.Format(borrowed.BorrowedAt));
            insert.Parameters.AddWithValue("$DueAt", SqliteTime.Format(borrowed.DueAt));

            try
            {
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqliteException exception)
                when (SqliteErrors.IsUniqueViolation(exception, "Loans.BookId"))
            {
                // A concurrent borrow won the race for this book. The caller's
                // transaction rolls back, including its event append.
                throw new BookAlreadyOnLoanException();
            }
        }

        await using var update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = "UPDATE Books SET IsAvailable = 0 WHERE BookId = $BookId;";
        update.Parameters.AddWithValue("$BookId", borrowed.BookId);
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ApplyLoanReturnedAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        LoanReturned returned,
        CancellationToken cancellationToken)
    {
        var loanId = StreamIds.ParseLoanId(streamId);

        await using (var updateLoan = connection.CreateCommand())
        {
            updateLoan.Transaction = transaction;
            updateLoan.CommandText = """
                UPDATE Loans
                SET ReturnedAt = $ReturnedAt,
                    DaysLate = $DaysLate,
                    FineAmount = $FineAmount,
                    FinePaid = $FinePaid
                WHERE LoanId = $LoanId
                  AND ReturnedAt IS NULL;
                """;
            updateLoan.Parameters.AddWithValue("$LoanId", loanId);
            updateLoan.Parameters.AddWithValue("$ReturnedAt", SqliteTime.Format(returned.ReturnedAt));
            updateLoan.Parameters.AddWithValue("$DaysLate", returned.DaysLate);
            updateLoan.Parameters.AddWithValue(
                "$FineAmount",
                returned.FineAmount.ToString("0.00", CultureInfo.InvariantCulture));
            updateLoan.Parameters.AddWithValue("$FinePaid", returned.FineAmount == 0m ? 1 : 0);

            var affected = await updateLoan.ExecuteNonQueryAsync(cancellationToken);
            if (affected != 1)
            {
                throw new InvalidOperationException(
                    $"Loan {loanId} was not active while applying LoanReturned.");
            }
        }

        await using var updateBook = connection.CreateCommand();
        updateBook.Transaction = transaction;
        updateBook.CommandText = """
            UPDATE Books
            SET IsAvailable = 1
            WHERE BookId = (SELECT BookId FROM Loans WHERE LoanId = $LoanId);
            """;
        updateBook.Parameters.AddWithValue("$LoanId", loanId);
        await updateBook.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ApplyLoanFinePaidAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string streamId,
        LoanFinePaid paid,
        CancellationToken cancellationToken)
    {
        _ = paid;
        var loanId = StreamIds.ParseLoanId(streamId);

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Loans
            SET FinePaid = 1
            WHERE LoanId = $LoanId
              AND ReturnedAt IS NOT NULL
              AND FinePaid = 0;
            """;
        command.Parameters.AddWithValue("$LoanId", loanId);

        var affected = await command.ExecuteNonQueryAsync(cancellationToken);
        if (affected != 1)
        {
            throw new InvalidOperationException(
                $"Loan {loanId} had no unpaid fine while applying LoanFinePaid.");
        }
    }
}
