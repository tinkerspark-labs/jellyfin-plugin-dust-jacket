using System.Net;
using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AudibleClientTests
{
    private static readonly string ProductJson = Fixtures.Read("audible-product.json");
    private static readonly string SearchJson = Fixtures.Read("audible-search.json");

    private sealed class CountingLimiter : IRateLimiter
    {
        public int Calls { get; private set; }

        public Task WaitAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed record Setup(AudibleClient Client, FakeHandler Handler, FakeClock Clock, CountingLimiter Limiter);

    private static Setup Make(Action<FakeHandler> script, AudibleClientOptions? options = null)
    {
        var handler = new FakeHandler();
        script(handler);
        var clock = new FakeClock();
        var limiter = new CountingLimiter();
        var settings = options ?? new AudibleClientOptions();
        var client = new AudibleClient(new HttpClient(handler), () => settings, limiter, () => clock.Now, clock.Delay);
        return new Setup(client, handler, clock, limiter);
    }

    [Fact]
    public async Task A_book_is_asked_for_by_asin_on_the_regions_host()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, ProductJson));

        var book = await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);

        Assert.Equal("Test Saga: The Second", book!.Title);
        var url = s.Handler.Requests[0].RequestUri!.ToString();
        Assert.StartsWith("https://api.audible.com.au/1.0/catalog/products/B0TESTAUDB?", url);
        Assert.Contains("response_groups=", url);
        Assert.Contains("series", url);
        Assert.Contains("JellyfinDustJacket", s.Handler.Requests[0].Headers.UserAgent.ToString());
    }

    [Theory]
    [InlineData("us", "https://api.audible.com/")]
    [InlineData("uk", "https://api.audible.co.uk/")]
    [InlineData("de", "https://api.audible.de/")]
    [InlineData("au", "https://api.audible.com.au/")]
    [InlineData("unknown", "https://api.audible.com/")]
    public async Task The_region_chooses_the_host(string region, string start)
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, ProductJson), new AudibleClientOptions { Region = region });

        await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);

        Assert.StartsWith(start, s.Handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public void The_default_region_is_australia()
    {
        Assert.Equal("au", new AudibleClientOptions().Region);
        Assert.Equal("https://api.audible.com.au", new AudibleClientOptions().ResolveBaseUrl());
    }

    [Fact]
    public async Task A_custom_address_replaces_the_regions_host()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, ProductJson), new AudibleClientOptions { BaseUrl = "http://my-audible.invalid:8/" });

        await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);

        Assert.StartsWith("http://my-audible.invalid:8/1.0/catalog/products/", s.Handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_second_request_for_the_same_book_comes_from_the_cache()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, ProductJson));

        await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);
        await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);

        Assert.Single(s.Handler.Requests);
        Assert.Equal(1, s.Limiter.Calls);
    }

    [Fact]
    public async Task An_unknown_book_gives_nothing_and_is_remembered()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, """{"product":{"asin":"B0TESTCCCC"}}"""));

        Assert.Null(await s.Client.GetBookAsync("B0TESTCCCC", CancellationToken.None));
        Assert.Null(await s.Client.GetBookAsync("B0TESTCCCC", CancellationToken.None));

        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task A_service_failure_gives_nothing_and_is_not_remembered_once_the_pause_is_over()
    {
        var options = new AudibleClientOptions { MaxRetries = 0 };
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}").Reply(HttpStatusCode.OK, ProductJson), options);

        Assert.Null(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
        s.Clock.Now += options.FailurePause;
        Assert.NotNull(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
    }

    [Fact]
    public async Task After_a_failure_the_service_is_left_alone_for_the_pause()
    {
        var options = new AudibleClientOptions { MaxRetries = 0 };
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}"), options);

        Assert.Null(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
        s.Clock.Now += options.FailurePause - TimeSpan.FromSeconds(1);
        Assert.Null(await s.Client.GetBookAsync("B0TESTAUDC", CancellationToken.None));
        Assert.Null(await s.Client.SearchAsync("A title", "An author", CancellationToken.None));

        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task Rate_limiting_is_waited_out()
    {
        var s = Make(h => h.Reply((HttpStatusCode)429, "{}").Reply(HttpStatusCode.OK, ProductJson));

        Assert.NotNull(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
        Assert.Single(s.Clock.Delays);
    }

    [Fact]
    public async Task An_invalid_asin_makes_no_request()
    {
        var s = Make(_ => { });

        Assert.Null(await s.Client.GetBookAsync("nope", CancellationToken.None));
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task A_search_sends_the_title_and_author_safely_encoded()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, SearchJson));

        var result = await s.Client.SearchAsync("Tale & Co?", "A. Writer", CancellationToken.None);

        Assert.Equal(2, result!.Candidates.Count);
        var query = s.Handler.Requests[0].RequestUri!.Query;
        Assert.Contains("title=Tale%20%26%20Co%3F", query);
        Assert.Contains("author=A.%20Writer", query);
        Assert.Contains("num_results=50", query);
    }

    [Fact]
    public async Task The_same_search_comes_from_the_cache()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, SearchJson));

        await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);
        await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);

        Assert.Single(s.Handler.Requests);
    }

    [Theory]
    [InlineData("", "A")]
    [InlineData("T", "  ")]
    public async Task A_search_without_a_title_or_author_makes_no_request(string title, string author)
    {
        var s = Make(_ => { });

        Assert.Null(await s.Client.SearchAsync(title, author, CancellationToken.None));
        Assert.Empty(s.Handler.Requests);
    }

    private static AudibleClientOptions WithFallback(string fallback) => new() { MaxRetries = 0, FallbackRegion = fallback };

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"product":{"asin":"B0TESTAUDB"}}""")]
    [InlineData(HttpStatusCode.NotFound, "{}")]
    public async Task A_book_the_regions_store_does_not_have_is_asked_of_the_fallback_store(HttpStatusCode status, string body)
    {
        var s = Make(h => h.Reply(status, body).Reply(HttpStatusCode.OK, ProductJson), WithFallback("us"));

        var book = await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None);

        Assert.Equal("Test Saga: The Second", book!.Title);
        Assert.StartsWith("https://api.audible.com.au/", s.Handler.Requests[0].RequestUri!.ToString());
        Assert.StartsWith("https://api.audible.com/", s.Handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_service_that_is_down_is_not_asked_again_in_the_fallback_store()
    {
        var s = Make(h => h.Reply(HttpStatusCode.ServiceUnavailable, "{}"), WithFallback("us"));

        Assert.Null(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
        Assert.Single(s.Handler.Requests);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" AU ")]
    public async Task No_fallback_or_the_same_store_makes_no_second_request(string fallback)
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, "{}"), WithFallback(fallback));

        Assert.Null(await s.Client.GetBookAsync("B0TESTAUDB", CancellationToken.None));
        Assert.Single(s.Handler.Requests);
    }

    private const string EmptySearch = """{"products":[],"total_results":0}""";

    [Fact]
    public async Task A_search_the_regions_store_finds_nothing_for_is_made_in_the_fallback_store()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, EmptySearch).Reply(HttpStatusCode.OK, SearchJson), WithFallback("us"));

        var result = await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);

        Assert.NotEmpty(result!.Candidates);
        Assert.StartsWith("https://api.audible.com.au/", s.Handler.Requests[0].RequestUri!.ToString());
        Assert.StartsWith("https://api.audible.com/", s.Handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_search_that_finds_editions_in_the_regions_store_makes_no_second_request()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, SearchJson), WithFallback("us"));

        await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);

        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task A_search_that_finds_nothing_in_either_store_returns_the_empty_answer()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, EmptySearch).Reply(HttpStatusCode.OK, EmptySearch), WithFallback("us"));

        var result = await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);

        Assert.Empty(result!.Candidates);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task A_search_with_no_fallback_store_makes_no_second_request()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, EmptySearch), WithFallback(""));

        await s.Client.SearchAsync("Searchable Tale", "Search Author", CancellationToken.None);

        Assert.Single(s.Handler.Requests);
    }
}
