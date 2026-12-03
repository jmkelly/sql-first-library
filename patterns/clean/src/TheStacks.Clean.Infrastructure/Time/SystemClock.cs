using TheStacks.Clean.Application.Abstractions;

namespace TheStacks.Clean.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
