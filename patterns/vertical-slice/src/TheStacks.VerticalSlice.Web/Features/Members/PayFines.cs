using Dapper;
using Microsoft.Data.Sqlite;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Members;

/// <summary>
/// Pay-fines slice. BEGIN IMMEDIATE serializes payment with the Borrow slice, so
/// a member cannot slip a borrow through while their balance is being cleared.
/// </summary>
public static class PayFines
{
    private const string MemberSql = """
        SELECT MemberId
        FROM Members
        WHERE MemberId = @MemberId;
        """;

    private const string OutstandingTotalSql = """
        SELECT CAST(COALESCE(SUM(FineAmount), 0) AS REAL)
        FROM Loans
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0;
        """;

    private const string MarkFinesPaidSql = """
        UPDATE Loans
        SET FinePaid = 1
        WHERE MemberId = @MemberId
          AND ReturnedAt IS NOT NULL
          AND FinePaid = 0;
        """;

    public static IEndpointRouteBuilder MapPayFines(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/members/{memberId:int}/pay-fines", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        int memberId,
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(
            new CommandDefinition("BEGIN IMMEDIATE;", cancellationToken: cancellationToken));

        try
        {
            var existingMemberId = await connection.ExecuteScalarAsync<int?>(
                new CommandDefinition(
                    MemberSql,
                    new { MemberId = memberId },
                    cancellationToken: cancellationToken));

            if (existingMemberId is null)
            {
                throw ApiException.NotFound("Member not found.");
            }

            var amountPaid = await connection.ExecuteScalarAsync<decimal>(
                new CommandDefinition(
                    OutstandingTotalSql,
                    new { MemberId = memberId },
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition(
                    MarkFinesPaidSql,
                    new { MemberId = memberId },
                    cancellationToken: cancellationToken));

            await connection.ExecuteAsync(
                new CommandDefinition("COMMIT;", cancellationToken: cancellationToken));

            return Results.Ok(new PayFinesResponse(memberId, amountPaid));
        }
        catch
        {
            await RollbackAsync(connection);
            throw;
        }
    }

    private static async Task RollbackAsync(SqliteConnection connection)
    {
        try
        {
            await connection.ExecuteAsync(
                new CommandDefinition("ROLLBACK;", cancellationToken: CancellationToken.None));
        }
        catch
        {
            // The transaction may already be completed; disposal is the final guard.
        }
    }

    public sealed record PayFinesResponse(int MemberId, decimal AmountPaid);
}
