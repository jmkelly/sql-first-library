using Dapper;
using Microsoft.Data.Sqlite;
using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Application.ReadModels;
using TheStacks.Cqrs.Infrastructure.Bootstrap;

namespace TheStacks.Cqrs.Infrastructure.ReadModel;

/// <summary>
/// Dapper reads over the explicit projection views. This class has no DbContext
/// dependency, so nothing on the query path can accidentally load a write
/// aggregate or track an entity.
/// </summary>
public sealed class DapperLibraryReadModel(DatabaseHost database) : ILibraryReadModel
{
    public async Task<IReadOnlyList<BookView>> GetBooksAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(database.ConnectionString);
        var rows = await connection.QueryAsync<BookView>(
            new CommandDefinition(ReadViewSql.Books, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<MemberView>> GetMembersAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(database.ConnectionString);
        var rows = await connection.QueryAsync<MemberView>(
            new CommandDefinition(ReadViewSql.Members, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<LoanView>> GetLoansAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(database.ConnectionString);

        var rows = memberId is null
            ? await connection.QueryAsync<LoanView>(
                new CommandDefinition(ReadViewSql.Loans, cancellationToken: cancellationToken))
            : await connection.QueryAsync<LoanView>(
                new CommandDefinition(
                    ReadViewSql.LoansByMember,
                    new { MemberId = memberId.Value },
                    cancellationToken: cancellationToken));

        return rows.AsList();
    }
}
