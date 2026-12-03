using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class MinIntervalRateLimiterTests
{
    private static (MinIntervalRateLimiter Limiter, FakeClock Clock) Make(double seconds)
    {
        var clock = new FakeClock();
        return (new MinIntervalRateLimiter(TimeSpan.FromSeconds(seconds), () => clock.Now, clock.Delay), clock);
    }

    [Fact]
    public async Task The_first_call_does_not_wait()
    {
        var (limiter, clock) = Make(1);

        await limiter.WaitAsync(CancellationToken.None);

        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task A_second_call_straight_after_waits_the_whole_interval()
    {
        var (limiter, clock) = Make(1);

        await limiter.WaitAsync(CancellationToken.None);
        await limiter.WaitAsync(CancellationToken.None);

        Assert.Equal(new[] { TimeSpan.FromSeconds(1) }, clock.Delays);
    }

    [Fact]
    public async Task A_call_part_way_through_the_interval_waits_only_the_rest()
    {
        var (limiter, clock) = Make(1);

        await limiter.WaitAsync(CancellationToken.None);
        clock.Now += TimeSpan.FromMilliseconds(400);
        await limiter.WaitAsync(CancellationToken.None);

        Assert.Equal(new[] { TimeSpan.FromMilliseconds(600) }, clock.Delays);
    }

    [Fact]
    public async Task A_call_after_the_interval_has_passed_does_not_wait()
    {
        var (limiter, clock) = Make(1);

        await limiter.WaitAsync(CancellationToken.None);
        clock.Now += TimeSpan.FromSeconds(5);
        await limiter.WaitAsync(CancellationToken.None);

        Assert.Empty(clock.Delays);
    }

    [Fact]
    public async Task A_cancelled_wait_throws()
    {
        var (limiter, _) = Make(1);
        await limiter.WaitAsync(CancellationToken.None);
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => limiter.WaitAsync(source.Token));
    }
}
