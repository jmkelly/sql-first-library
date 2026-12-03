using System.Globalization;
using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Infrastructure.Database;

namespace TheStacks.EventSourcing.Infrastructure.Projections;

/// <summary>
/// The API's only read path. Every query reads the projection tables.
/// </summary>
public sealed class LibraryQueries
{
    private readonly DatabaseConnection _database;

    public LibraryQueries(DatabaseConnection database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<BookView>> GetBooksAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT BookId, Title, Author, Isbn, IsAvailable
            FROM Books
            ORDER BY Title;
            """;

        var books = new List<BookView>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            books.Add(new BookView(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetBoolean(4)));
        }

        return books;
    }

    public async Task<IReadOnlyList<MemberView>> GetMembersAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                m.MemberId,
                m.FullName,
                m.Email,
                m.IsActive,
                m.JoinedAt,
                (SELECT COUNT(*)
                 FROM Loans AS l
                 WHERE l.MemberId = m.MemberId
                   AND l.ReturnedAt IS NULL) AS ActiveLoans,
                (SELECT COALESCE(SUM(CAST(l.FineAmount AS REAL)), 0)
                 FROM Loans AS l
                 WHERE l.MemberId = m.MemberId
                   AND l.ReturnedAt IS NOT NULL
                   AND l.FinePaid = 0) AS OutstandingFines
            FROM Members AS m
            ORDER BY m.FullName;
            """;

        var members = new List<MemberView>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            members.Add(new MemberView(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetBoolean(3),
                SqliteTime.Parse(reader.GetString(4)),
                reader.GetInt32(5),
                Convert.ToDecimal(reader.GetDouble(6), CultureInfo.InvariantCulture)));
        }

        return members;
    }

    public async Task<IReadOnlyList<LoanView>> GetLoansAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _database.Create();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                l.LoanId,
                l.MemberId,
                m.FullName AS MemberName,
                l.BookId,
                b.Title AS BookTitle,
                l.BorrowedAt,
                l.DueAt,
                l.ReturnedAt,
                l.FineAmount,
                l.FinePaid,
                CASE
                    WHEN l.ReturnedAt IS NULL
                     AND strftime('%Y-%m-%dT%H:%M:%fZ','now') > l.DueAt
                        THEN CAST(julianday(date('now')) - julianday(date(l.DueAt)) AS INTEGER)
                    ELSE 0
                END AS DaysOverdue
            FROM Loans AS l
            INNER JOIN Members AS m ON m.MemberId = l.MemberId
            INNER JOIN Books AS b ON b.BookId = l.BookId
            WHERE $MemberId IS NULL OR l.MemberId = $MemberId
            ORDER BY l.BorrowedAt DESC, l.LoanId DESC;
            """;
        command.Parameters.AddWithValue("$MemberId", (object?)memberId ?? DBNull.Value);

        var loans = new List<LoanView>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            loans.Add(new LoanView(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetInt32(3),
                reader.GetString(4),
                SqliteTime.Parse(reader.GetString(5)),
                SqliteTime.Parse(reader.GetString(6)),
                reader.IsDBNull(7) ? null : SqliteTime.Parse(reader.GetString(7)),
                decimal.Parse(reader.GetString(8), CultureInfo.InvariantCulture),
                reader.GetBoolean(9),
                reader.GetInt32(10)));
        }

        return loans;
    }
}
