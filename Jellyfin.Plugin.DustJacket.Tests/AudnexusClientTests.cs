using System.Net;
using System.Net.Http.Headers;
using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AudnexusClientTests
{
    private static readonly string BookJson = Fixtures.Read("audnexus-book-series.json");
    private static readonly string NotFoundJson = Fixtures.Read("audnexus-error-region.json");
    private static readonly string RateLimitJson = Fixtures.Read("audnexus-error-ratelimit.json");

    private sealed class CountingLimiter : IRateLimiter
    {
        public int Calls { get; private set; }

        public Task WaitAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed record Setup(AudnexusClient Client, FakeHandler Handler, FakeClock Clock, CountingLimiter Limiter);

    private static Setup Make(Action<FakeHandler> script, AudnexusClientOptions? options = null)
    {
        var handler = new FakeHandler();
        script(handler);
        var clock = new FakeClock();
        var limiter = new CountingLimiter();
        var cache = new TimedCache<string, AudnexusParseResult>(() => clock.Now, 100);
        var client = new AudnexusClient(new HttpClient(handler), options ?? new AudnexusClientOptions(), limiter, cache, clock.Delay, () => clock.Now);
        return new Setup(client, handler, clock, limiter);
    }

    [Fact]
    public async Task A_found_book_is_returned_and_the_request_is_built_correctly()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson));

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("B0TESTAAAA", result.Book!.Asin);
        var request = Assert.Single(s.Handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://api.audnex.us/books/B0TESTAAAA?region=au", request.RequestUri!.ToString());
    }

    [Fact]
    public async Task A_descriptive_user_agent_is_sent()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson));

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        var agent = s.Handler.Requests[0].Headers.UserAgent.ToString();
        Assert.Contains("JellyfinDustJacket", agent);
    }

    [Fact]
    public async Task The_service_address_and_region_can_be_changed()
    {
        var options = new AudnexusClientOptions { BaseUrl = "http://my-audnexus.invalid:3000/", Region = "uk" };
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson), options);

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("http://my-audnexus.invalid:3000/books/B0TESTAAAA?region=uk", s.Handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_second_lookup_of_the_same_book_comes_from_the_cache()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson));

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);
        var again = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("B0TESTAAAA", again.Book!.Asin);
        Assert.Single(s.Handler.Requests);
        Assert.Equal(1, s.Limiter.Calls);
    }

    [Fact]
    public async Task A_cached_book_is_fetched_again_after_its_lifetime()
    {
        var options = new AudnexusClientOptions { SuccessTtl = TimeSpan.FromHours(1) };
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson).Reply(HttpStatusCode.OK, BookJson), options);

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);
        s.Clock.Now += TimeSpan.FromHours(2);
        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task A_not_found_answer_is_returned_as_an_error_and_remembered_for_a_while()
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, NotFoundJson));

        var first = await s.Client.GetBookAsync("B0TESTCCCC", CancellationToken.None);
        var second = await s.Client.GetBookAsync("B0TESTCCCC", CancellationToken.None);

        Assert.Equal("REGION_UNAVAILABLE", first.Error!.Code);
        Assert.Equal("REGION_UNAVAILABLE", second.Error!.Code);
        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task A_rate_limit_answer_waits_the_requested_time_then_retries()
    {
        var s = Make(h => h.Reply((HttpStatusCode)429, RateLimitJson).Reply(HttpStatusCode.OK, BookJson));

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("B0TESTAAAA", result.Book!.Asin);
        Assert.Equal(2, s.Handler.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(60) }, s.Clock.Delays);
    }

    [Fact]
    public async Task An_over_long_retry_request_is_capped()
    {
        const string huge = """{"error":{"code":"RATE_LIMIT_EXCEEDED","details":{"retryAfterSeconds":86400}}}""";
        var options = new AudnexusClientOptions { MaxRetryDelay = TimeSpan.FromSeconds(30) };
        var s = Make(h => h.Reply((HttpStatusCode)429, huge).Reply(HttpStatusCode.OK, BookJson), options);

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal(new[] { TimeSpan.FromSeconds(30) }, s.Clock.Delays);
    }

    [Fact]
    public async Task A_retry_after_header_is_used_when_the_body_has_no_delay()
    {
        var s = Make(h => h.Reply((HttpStatusCode)429, "{}", r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7)))
            .Reply(HttpStatusCode.OK, BookJson));

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal(new[] { TimeSpan.FromSeconds(7) }, s.Clock.Delays);
    }

    [Fact]
    public async Task Persistent_rate_limiting_gives_up_after_the_retries_and_is_not_cached()
    {
        var options = new AudnexusClientOptions { MaxRetries = 2 };
        var s = Make(h => h.Reply((HttpStatusCode)429, RateLimitJson).Reply((HttpStatusCode)429, RateLimitJson).Reply((HttpStatusCode)429, RateLimitJson)
            .Reply(HttpStatusCode.OK, BookJson), options);

        var failed = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);
        s.Clock.Now += options.FailurePause;
        var later = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("RATE_LIMIT_EXCEEDED", failed.Error!.Code);
        Assert.Equal(4, s.Handler.Requests.Count);
        Assert.Equal("B0TESTAAAA", later.Book!.Asin);
    }

    [Fact]
    public async Task A_server_error_is_retried_with_a_growing_pause()
    {
        var options = new AudnexusClientOptions { Backoff = TimeSpan.FromSeconds(2), MaxRetries = 2 };
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}").Reply(HttpStatusCode.BadGateway, "{}").Reply(HttpStatusCode.OK, BookJson), options);

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("B0TESTAAAA", result.Book!.Asin);
        Assert.Equal(new[] { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, s.Clock.Delays);
    }

    [Fact]
    public async Task A_network_failure_is_retried_and_then_reported_as_an_error()
    {
        var options = new AudnexusClientOptions { MaxRetries = 1 };
        var s = Make(h => h.Throw(new HttpRequestException("down")).Throw(new HttpRequestException("still down")), options);

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("NETWORK_ERROR", result.Error!.Code);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task After_a_failure_other_books_are_not_asked_for_until_the_pause_is_over()
    {
        var options = new AudnexusClientOptions { MaxRetries = 0 };
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}").Reply(HttpStatusCode.OK, BookJson), options);

        Assert.Equal("SERVER_ERROR", (await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None)).Error!.Code);
        s.Clock.Now += options.FailurePause - TimeSpan.FromSeconds(1);
        Assert.Equal("SERVICE_PAUSED", (await s.Client.GetBookAsync("B0TESTBBBB", CancellationToken.None)).Error!.Code);
        Assert.Single(s.Handler.Requests);

        s.Clock.Now += TimeSpan.FromSeconds(1);
        Assert.NotNull((await s.Client.GetBookAsync("B0TESTBBBB", CancellationToken.None)).Book);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task An_invalid_asin_is_rejected_without_any_request()
    {
        var s = Make(_ => { });

        var result = await s.Client.GetBookAsync("not an asin", CancellationToken.None);

        Assert.Equal("INVALID_ASIN", result.Error!.Code);
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task Every_real_request_goes_through_the_rate_limiter()
    {
        var s = Make(h => h.Reply((HttpStatusCode)429, RateLimitJson).Reply(HttpStatusCode.OK, BookJson));

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal(2, s.Limiter.Calls);
    }

    [Fact]
    public async Task Settings_are_read_at_each_call_so_a_changed_address_applies_without_a_restart()
    {
        var handler = new FakeHandler().Reply(HttpStatusCode.OK, BookJson).Reply(HttpStatusCode.OK, BookJson);
        var clock = new FakeClock();
        var current = new AudnexusClientOptions { BaseUrl = "http://first.invalid" };
        var client = new AudnexusClient(
            new HttpClient(handler),
            () => current,
            new CountingLimiter(),
            new TimedCache<string, AudnexusParseResult>(() => clock.Now, 100),
            clock.Delay);

        await client.GetBookAsync("B0TESTAAAA", CancellationToken.None);
        current = new AudnexusClientOptions { BaseUrl = "http://second.invalid", Region = "uk" };
        await client.GetBookAsync("B0TESTBBBB", CancellationToken.None);

        Assert.Equal("http://first.invalid/books/B0TESTAAAA?region=au", handler.Requests[0].RequestUri!.ToString());
        Assert.Equal("http://second.invalid/books/B0TESTBBBB?region=uk", handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public void The_default_region_is_australia()
    {
        Assert.Equal("au", new AudnexusClientOptions().Region);
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, BookJson));
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => s.Client.GetBookAsync("B0TESTAAAA", source.Token));
    }

    private static AudnexusClientOptions WithFallback(string? fallback) => new() { MaxRetries = 0, FallbackRegion = fallback ?? string.Empty };

    [Fact]
    public async Task A_book_missing_in_the_region_is_asked_of_the_fallback_region()
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, NotFoundJson).Reply(HttpStatusCode.OK, BookJson), WithFallback("us"));

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.NotNull(result.Book);
        Assert.Equal(2, s.Handler.Requests.Count);
        Assert.EndsWith("region=au", s.Handler.Requests[0].RequestUri!.Query);
        Assert.EndsWith("region=us", s.Handler.Requests[1].RequestUri!.Query);
    }

    [Fact]
    public async Task When_neither_region_has_the_book_the_first_regions_answer_is_returned()
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, NotFoundJson).Reply(HttpStatusCode.NotFound, "{}"), WithFallback("us"));

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Null(result.Book);
        Assert.Equal("REGION_UNAVAILABLE", result.Error!.Code);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task A_service_that_is_down_is_not_asked_again_in_the_fallback_region()
    {
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}"), WithFallback("us"));

        var result = await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Equal("SERVER_ERROR", result.Error!.Code);
        Assert.Single(s.Handler.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" AU ")]
    public async Task No_fallback_or_the_same_region_makes_no_second_request(string fallback)
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, NotFoundJson), WithFallback(fallback));

        await s.Client.GetBookAsync("B0TESTAAAA", CancellationToken.None);

        Assert.Single(s.Handler.Requests);
    }
}
