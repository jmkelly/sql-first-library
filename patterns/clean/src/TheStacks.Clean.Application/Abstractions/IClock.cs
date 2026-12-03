namespace TheStacks.Clean.Application.Abstractions;

/// <summary>
/// The application's only view of time. Tests replace this with a fixed clock.
/// </summary>
public interface IClock
{
    DateTime UtcNow { get; }
}
