using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Infrastructure.Persistence;
using TheStacks.Ddd.Web;

namespace TheStacks.Ddd.Tests.Integration;

/// <summary>
/// One application and one private temporary SQLite file for the integration
/// run. The app creates its schema and seeds its catalogue; this fixture only
/// provides unique members and books per test.
/// </summary>
public sealed class DddApiFixture : IAsyncLifetime
{
    private WebApplicationFactory<Program> _factory = null!;
    private string _databasePath = string.Empty;

    public HttpClient Client { get; private set; } = null!;

    public string ConnectionString { get; private set; } = string.Empty;

    public Task InitializeAsync()
    {
        _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"the-stacks-ddd-{Guid.NewGuid():N}.db");

        ConnectionString =
            $"Data Source={_databasePath};Mode=ReadWriteCreate;Pooling=False;Default Timeout=30;Foreign Keys=True";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.UseSetting($"ConnectionStrings:{DatabaseHost.DatabaseName}", ConnectionString));

        // Creating the client starts the host, which creates the schema and seeds.
        Client = _factory.CreateClient();

        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Client.Dispose();
        _factory.Dispose();

        foreach (var path in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        return Task.CompletedTask;
    }

    public async Task<int> CreateMemberAsync(bool isActive = true)
    {
        await using var db = CreateDbContext();

        var suffix = Guid.NewGuid().ToString("N");
        var member = Member.Register(
            $"Test Member {suffix}",
            new Email($"{suffix}@test.local"),
            isActive,
            DateTime.UtcNow);

        db.Members.Add(member);
        await db.SaveChangesAsync();

        return member.Id.Value;
    }

    public async Task<int> CreateBookAsync()
    {
        await using var db = CreateDbContext();

        var suffix = Guid.NewGuid().ToString("N")[..12];
        var book = Book.Register($"Test Book {suffix}", "Test Author", $"TEST-{suffix}");

        db.Books.Add(book);
        await db.SaveChangesAsync();

        return book.Id.Value;
    }

    public async Task MoveLoanIntoPastAsync(int loanId, int daysLate)
    {
        await using var db = CreateDbContext();

        var now = DateTime.UtcNow;
        var borrowedAt = now.AddDays(-(daysLate + 14));
        var dueAt = now.AddDays(-daysLate);

        var affected = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Loans SET BorrowedAt = {borrowedAt}, DueAt = {dueAt} WHERE LoanId = {loanId}");

        Assert.Equal(1, affected);
    }

    private StacksDddDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<StacksDddDbContext>()
            .UseSqlite(ConnectionString)
            .Options;

        return new StacksDddDbContext(options);
    }
}

[CollectionDefinition("ddd-api", DisableParallelization = true)]
public sealed class DddApiCollection : ICollectionFixture<DddApiFixture>
{
}
