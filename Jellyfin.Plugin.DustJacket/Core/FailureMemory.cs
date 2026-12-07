namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Remembers that a service just failed (after all retries), so the next lookups skip it for a while instead of each spending
/// the full retries on a service that is down.
/// </summary>
public sealed class FailureMemory
{
    private readonly Func<DateTimeOffset> _now;
    private long _pausedUntilTicks;

    public FailureMemory(Func<DateTimeOffset>? now = null) => _now = now ?? (() => DateTimeOffset.UtcNow);

    public bool Paused => _now().UtcTicks < Interlocked.Read(ref _pausedUntilTicks);

    public void Failed(TimeSpan pause) => Interlocked.Exchange(ref _pausedUntilTicks, (_now() + pause).UtcTicks);
}
