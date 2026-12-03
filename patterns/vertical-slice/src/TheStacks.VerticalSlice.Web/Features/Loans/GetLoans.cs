using System.Data;
using Dapper;
using TheStacks.VerticalSlice.Web.Infrastructure;

namespace TheStacks.VerticalSlice.Web.Features.Loans;

/// <summary>
/// Loan ledger slice. The optional member filter is part of this slice's query,
/// and DaysOverdue is computed for active loans only.
/// </summary>
public static class GetLoans
{
    private const string Sql = """
        SELECT
            l.LoanId,
            l.MemberId,
            m.FullName AS MemberName,
            l.BookId,
            b.Title AS BookTitle,
            l.BorrowedAt,
            l.DueAt,
            l.ReturnedAt,
            CAST(l.FineAmount AS REAL) AS FineAmount,
            l.FinePaid,
            CASE
                WHEN l.ReturnedAt IS NULL
                 AND julianday('now') > julianday(l.DueAt)
                    THEN CAST(julianday('now') - julianday(l.DueAt) AS INTEGER)
                ELSE 0
            END AS DaysOverdue
        FROM Loans AS l
        INNER JOIN Members AS m ON m.MemberId = l.MemberId
        INNER JOIN Books AS b ON b.BookId = l.BookId
        WHERE @MemberId IS NULL OR l.MemberId = @MemberId
        ORDER BY l.BorrowedAt DESC, l.LoanId DESC;
        """;

    public static IEndpointRouteBuilder MapGetLoans(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/loans", HandleAsync);
        return app;
    }

    private static async Task<IResult> HandleAsync(
        int? memberId,
        SqliteConnectionFactory database,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);

        var parameters = new DynamicParameters();
        parameters.Add("@MemberId", memberId, DbType.Int32);

        var loans = await connection.QueryAsync<LoanResponse>(
            new CommandDefinition(Sql, parameters, cancellationToken: cancellationToken));

        return Results.Ok(loans);
    }

    public sealed class LoanResponse
    {
        public int LoanId { get; set; }

        public int MemberId { get; set; }

        public string MemberName { get; set; } = string.Empty;

        public int BookId { get; set; }

        public string BookTitle { get; set; } = string.Empty;

        public string BorrowedAt { get; set; } = string.Empty;

        public string DueAt { get; set; } = string.Empty;

        public string? ReturnedAt { get; set; }

        public decimal FineAmount { get; set; }

        public bool FinePaid { get; set; }

        public int DaysOverdue { get; set; }
    }
}
