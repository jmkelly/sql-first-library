using Microsoft.Data.Sqlite;
using TheStacks.EventSourcing.Domain;
using TheStacks.EventSourcing.Infrastructure.Application;
using TheStacks.EventSourcing.Infrastructure.Database;
using TheStacks.EventSourcing.Infrastructure.Events;
using TheStacks.EventSourcing.Infrastructure.Projections;
using TheStacks.EventSourcing.Infrastructure.Seeding;

namespace TheStacks.EventSourcing.Tests;

/// <summary>
/// One temporary SQLite file for the whole test run. No Docker and no server.
/// Tests create unique event-sourced members and books, so they can share the
/// file and still rebuild the projections safely.
/// </summary>
public sealed class SqliteFixture : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "the-stacks-event-sourcing-tests",
        Guid.NewGuid().ToString("N"));

    private DatabaseConnection _database = null!;
    private StacksWebFactory _web = null!;

    public string DatabasePath => Path.Combine(_directory, DatabaseBootstrapper.DatabaseFileName);

    public string ConnectionString { get; private set; } = string.Empty;

    public EventStore EventStore { get; private set; } = null!;

    public EventProjector Projector { get; private set; } = null!;

    public ProjectionRebuilder Rebuilder { get; private set; } = null!;

    public LibraryQueries Queries { get; private set; } = null!;

    public TestData Data { get; private set; } = null!;

    public LibraryService Service { get; private set; } = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_directory);

        ConnectionString = await DatabaseBootstrapper.InitializeAsync(
            DatabaseBootstrapper.BuildConnectionString(DatabasePath));

        _database = new DatabaseConnection { ConnectionString = ConnectionString };
        EventStore = new EventStore(_database);
        Projector = new EventProjector();
        Rebuilder = new ProjectionRebuilder(_database, EventStore, Projector);
        Queries = new LibraryQueries(_database);

        var seed = new SeedService(_database, EventStore, Projector);
        await seed.EnsureSeededAsync();
        await Rebuilder.RebuildAsync();

        Data = new TestData(_database, EventStore, Projector);
        Service = CreateService(TimeProvider.System);

        _web = new StacksWebFactory(ConnectionString);
        Client = _web.CreateClient();
    }

    public LibraryService CreateService(TimeProvider clock) =>
        new(_database, EventStore, Projector, clock, LibrarySettings.Default);

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await _web.DisposeAsync();
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}

[CollectionDefinition("database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<SqliteFixture>
{
}
