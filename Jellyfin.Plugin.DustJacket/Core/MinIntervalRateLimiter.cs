namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Spaces requests at least <c>interval</c> apart. Callers that arrive together are given consecutive slots.</summary>
public sealed class MinIntervalRateLimiter : IRateLimiter
{
    private readonly TimeSpan _interval;
    private readonly Func<DateTimeOffset> _now;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly object _gate = new();
    private DateTimeOffset _nextAllowed = DateTimeOffset.MinValue;

    public MinIntervalRateLimiter(TimeSpan interval, Func<DateTimeOffset>? now = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _interval = interval;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _delay = delay ?? Task.Delay;
    }

    public async Task WaitAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        TimeSpan wait;
        lock (_gate)
        {
            var now = _now();
            var slot = now > _nextAllowed ? now : _nextAllowed;
            _nextAllowed = slot + _interval;
            wait = slot - now;
        }

        if (wait > TimeSpan.Zero)
        {
            await _delay(wait, cancellationToken).ConfigureAwait(false);
        }
    }
}
