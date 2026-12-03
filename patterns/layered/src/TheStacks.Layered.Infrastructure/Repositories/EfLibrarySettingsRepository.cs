using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Domain.Entities;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Infrastructure.Repositories;

public sealed class EfLibrarySettingsRepository : ILibrarySettingsRepository
{
    private readonly LibraryDbContext _db;

    public EfLibrarySettingsRepository(LibraryDbContext db)
    {
        _db = db;
    }

    public Task<LibrarySettings> GetAsync(CancellationToken cancellationToken = default) =>
        _db.LibrarySettings
            .AsNoTracking()
            .SingleAsync(settings => settings.SettingId == 1, cancellationToken);
}
