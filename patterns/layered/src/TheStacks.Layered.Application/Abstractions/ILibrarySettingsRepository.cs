using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Application.Abstractions;

public interface ILibrarySettingsRepository
{
    Task<LibrarySettings> GetAsync(CancellationToken cancellationToken = default);
}
