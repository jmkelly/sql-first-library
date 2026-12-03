using TheStacks.EventSourcing.Infrastructure.Projections;
using TheStacks.EventSourcing.Infrastructure.Seeding;

namespace TheStacks.EventSourcing.Infrastructure.Database;

/// <summary>
/// One startup sequence: resolve the SQLite file, create the schema, append missing
/// seed streams, then rebuild the disposable projections from the event log.
/// </summary>
public sealed class DatabaseInitializer
{
    private readonly DatabaseHost _databaseHost;
    private readonly SeedService _seedService;
    private readonly ProjectionRebuilder _projectionRebuilder;

    public DatabaseInitializer(
        DatabaseHost databaseHost,
        SeedService seedService,
        ProjectionRebuilder projectionRebuilder)
    {
        _databaseHost = databaseHost;
        _seedService = seedService;
        _projectionRebuilder = projectionRebuilder;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _databaseHost.StartAsync(cancellationToken);
        await _seedService.EnsureSeededAsync(cancellationToken);
        await _projectionRebuilder.RebuildAsync(cancellationToken);
    }
}
