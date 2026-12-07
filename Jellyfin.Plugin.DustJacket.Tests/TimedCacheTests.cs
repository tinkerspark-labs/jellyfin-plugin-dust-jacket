using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class TimedCacheTests
{
    private static (TimedCache<string, string> Cache, FakeClock Clock) Make(int capacity = 100)
    {
        var clock = new FakeClock();
        return (new TimedCache<string, string>(() => clock.Now, capacity), clock);
    }

    [Fact]
    public void A_stored_value_is_returned_before_it_expires()
    {
        var (cache, clock) = Make();
        cache.Set("a", "one", TimeSpan.FromMinutes(10));
        clock.Now += TimeSpan.FromMinutes(9);

        Assert.True(cache.TryGet("a", out var value));
        Assert.Equal("one", value);
    }

    [Fact]
    public void A_value_is_gone_once_it_expires()
    {
        var (cache, clock) = Make();
        cache.Set("a", "one", TimeSpan.FromMinutes(10));
        clock.Now += TimeSpan.FromMinutes(10);

        Assert.False(cache.TryGet("a", out _));
    }

    [Fact]
    public void An_unknown_key_is_a_miss()
    {
        var (cache, _) = Make();

        Assert.False(cache.TryGet("nothing", out _));
    }

    [Fact]
    public void Setting_a_key_again_replaces_the_value_and_restarts_its_lifetime()
    {
        var (cache, clock) = Make();
        cache.Set("a", "one", TimeSpan.FromMinutes(10));
        clock.Now += TimeSpan.FromMinutes(8);
        cache.Set("a", "two", TimeSpan.FromMinutes(10));
        clock.Now += TimeSpan.FromMinutes(8);

        Assert.True(cache.TryGet("a", out var value));
        Assert.Equal("two", value);
    }

    [Fact]
    public void A_full_cache_drops_expired_entries_first_then_the_oldest()
    {
        var (cache, clock) = Make(capacity: 2);
        cache.Set("old", "1", TimeSpan.FromMinutes(1));
        clock.Now += TimeSpan.FromSeconds(10);
        cache.Set("newer", "2", TimeSpan.FromHours(1));
        clock.Now += TimeSpan.FromMinutes(2);

        cache.Set("newest", "3", TimeSpan.FromHours(1));

        Assert.False(cache.TryGet("old", out _));
        Assert.True(cache.TryGet("newer", out _));
        Assert.True(cache.TryGet("newest", out _));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void A_full_cache_with_nothing_expired_drops_the_oldest_entry()
    {
        var (cache, clock) = Make(capacity: 2);
        cache.Set("first", "1", TimeSpan.FromHours(1));
        clock.Now += TimeSpan.FromSeconds(1);
        cache.Set("second", "2", TimeSpan.FromHours(1));
        clock.Now += TimeSpan.FromSeconds(1);

        cache.Set("third", "3", TimeSpan.FromHours(1));

        Assert.False(cache.TryGet("first", out _));
        Assert.True(cache.TryGet("second", out _));
        Assert.True(cache.TryGet("third", out _));
    }

    [Fact]
    public void A_restored_entry_keeps_its_expiry_and_an_expired_one_is_dropped()
    {
        var (cache, clock) = Make();

        cache.Restore("alive", "one", clock.Now + TimeSpan.FromMinutes(5));
        cache.Restore("dead", "two", clock.Now - TimeSpan.FromSeconds(1));
        clock.Now += TimeSpan.FromMinutes(4);

        Assert.True(cache.TryGet("alive", out _));
        Assert.False(cache.TryGet("dead", out _));
        Assert.Equal(0, cache.Changes);
    }

    [Fact]
    public void The_change_count_rises_with_each_set_and_entries_list_only_what_has_not_expired()
    {
        var (cache, clock) = Make();
        cache.Set("a", "one", TimeSpan.FromMinutes(1));
        cache.Set("b", "two", TimeSpan.FromMinutes(10));
        clock.Now += TimeSpan.FromMinutes(2);

        var entries = cache.Entries(out var changes);

        Assert.Equal(2, changes);
        Assert.Equal("b", Assert.Single(entries).Key);
    }
}
