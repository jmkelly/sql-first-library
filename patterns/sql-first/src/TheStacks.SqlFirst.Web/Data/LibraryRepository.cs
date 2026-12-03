using System.Data;
using Microsoft.Data.SqlClient;

namespace TheStacks.SqlFirst.Web.Data;

/// <summary>
/// The app tier's only data access. Every call is an inline EXEC of a stored
/// procedure that returns JSON; results are passed through without reshaping.
/// </summary>
public sealed class LibraryRepository
{
    private readonly string _connectionString;

    public LibraryRepository(DatabaseHost database)
        : this(database.ConnectionString)
    {
    }

    // Used by the integration-test fixture, which owns its own container.
    public LibraryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public Task<string> GetBooksAsync(CancellationToken ct = default) =>
        ExecuteJsonAsync("EXEC dbo.usp_GetBooks", "[]", ct);

    public Task<string> GetMembersAsync(CancellationToken ct = default) =>
        ExecuteJsonAsync("EXEC dbo.usp_GetMembers", "[]", ct);

    public Task<string> GetLoansAsync(int? memberId, CancellationToken ct = default) =>
        ExecuteJsonAsync(
            "EXEC dbo.usp_GetLoans @MemberId",
            "[]",
            ct,
            new SqlParameter("@MemberId", SqlDbType.Int)
            {
                Value = (object?)memberId ?? DBNull.Value
            });

    public Task<string> BorrowBookAsync(int memberId, int bookId, CancellationToken ct = default) =>
        ExecuteJsonAsync(
            "EXEC dbo.usp_BorrowBook @MemberId, @BookId",
            "{}",
            ct,
            new SqlParameter("@MemberId", SqlDbType.Int) { Value = memberId },
            new SqlParameter("@BookId", SqlDbType.Int) { Value = bookId });

    public Task<string> ReturnBookAsync(int loanId, CancellationToken ct = default) =>
        ExecuteJsonAsync(
            "EXEC dbo.usp_ReturnBook @LoanId",
            "{}",
            ct,
            new SqlParameter("@LoanId", SqlDbType.Int) { Value = loanId });

    public Task<string> PayMemberFinesAsync(int memberId, CancellationToken ct = default) =>
        ExecuteJsonAsync(
            "EXEC dbo.usp_PayMemberFines @MemberId",
            "{}",
            ct,
            new SqlParameter("@MemberId", SqlDbType.Int) { Value = memberId });

    private async Task<string> ExecuteJsonAsync(
        string commandText,
        string emptyResult,
        CancellationToken ct,
        params SqlParameter[] parameters)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandType = CommandType.Text;
        command.CommandText = commandText;
        command.Parameters.AddRange(parameters);

        // FOR JSON returns a single nvarchar(max) value. ExecuteScalar truncates
        // large JSON payloads, so read the value through a data reader instead.
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct) || reader.IsDBNull(0))
        {
            return emptyResult;
        }

        return reader.GetString(0);
    }
}
