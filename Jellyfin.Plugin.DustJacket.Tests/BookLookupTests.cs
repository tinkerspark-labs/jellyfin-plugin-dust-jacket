using System.Net;
using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class BookLookupTests
{
    private static readonly string AudnexusJson = Fixtures.Read("audnexus-book-series.json");
    private static readonly string SidecarJson = Fixtures.Read("sidecar-full.json");
    private static readonly string BookPath = Path.Combine("media", "Author", "Book", "Book.m4b");
    private static readonly string SidecarPath = Path.Combine("media", "Author", "Book", "metadata.json");

    private sealed record Setup(BookLookup Lookup, FakeHandler Handler, List<string> Reads);

    private static Setup Make(Action<FakeHandler>? script = null, string? sidecar = null)
    {
        var handler = new FakeHandler();
        script?.Invoke(handler);
        var clock = new FakeClock();
        var client = new AudnexusClient(
            new HttpClient(handler), new AudnexusClientOptions { MaxRetries = 0 }, new NoLimit(),
            new TimedCache<string, AudnexusParseResult>(() => clock.Now, 100), clock.Delay);
        var reads = new List<string>();
        var lookup = new BookLookup(client, path =>
        {
            reads.Add(path);
            return path == SidecarPath ? sidecar : null;
        });
        return new Setup(lookup, handler, reads);
    }

    private static BookQuery Query(string? providerId = null, string? path = null, bool useSidecar = true, string? name = "Plain Name")
        => new(providerId, name, null, path ?? BookPath, useSidecar);

    [Fact]
    public async Task Without_a_file_the_asin_in_the_path_is_looked_up()
    {
        var path = Path.Combine("media", "Author", "Book [B0TESTAAAA]", "Book.m4b");
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson));

        var book = await s.Lookup.FindAsync(Query(path: path), CancellationToken.None);

        Assert.Equal("Test Saga, Book 2", book!.Title);
        Assert.Contains("/books/B0TESTAAAA", s.Handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task The_asin_in_the_files_own_name_wins_over_a_stale_id_on_the_book()
    {
        var path = Path.Combine("media", "Folder [B0TESTFOLD]", "Story [B0TESTAAAA].m4b");
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson));

        await s.Lookup.FindAsync(Query(providerId: "B0TESTSTAL", path: path), CancellationToken.None);

        Assert.Contains("/books/B0TESTAAAA", Assert.Single(s.Handler.Requests).RequestUri!.ToString());
    }

    [Fact]
    public async Task An_asin_only_in_a_folder_name_does_not_replace_the_id_on_the_book()
    {
        var path = Path.Combine("media", "Folder [B0TESTFOLD]", "Story.m4b");
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson));

        await s.Lookup.FindAsync(Query(providerId: "B0TESTSTAL", path: path), CancellationToken.None);

        Assert.Contains("/books/B0TESTSTAL", Assert.Single(s.Handler.Requests).RequestUri!.ToString());
    }

    [Fact]
    public async Task The_file_next_to_the_book_is_read()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson), SidecarJson);

        await s.Lookup.FindAsync(Query(), CancellationToken.None);

        Assert.Equal(new[] { SidecarPath }, s.Reads);
    }

    [Fact]
    public async Task The_files_asin_is_used_for_the_lookup_and_the_files_values_win()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson), SidecarJson);

        var book = await s.Lookup.FindAsync(Query(), CancellationToken.None);

        Assert.Contains("/books/B0TESTSIDE", Assert.Single(s.Handler.Requests).RequestUri!.ToString());
        Assert.Equal("Test Saga Three", book!.Title);
        Assert.Equal(3m, book.SeriesPrimary!.Position);
        Assert.Equal(new[] { "Sidecar Narrator" }, book.Narrators);
        Assert.Equal(4.5m, book.Rating);
        Assert.Equal("https://example.invalid/cover.jpg", book.ImageUrl);
    }

    [Fact]
    public async Task An_id_already_on_the_book_wins_over_the_files_asin()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson), SidecarJson);

        await s.Lookup.FindAsync(Query(providerId: "B0TESTPROV"), CancellationToken.None);

        Assert.Contains("/books/B0TESTPROV", s.Handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task An_all_digit_asin_from_the_users_file_is_looked_up()
    {
        var s = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson), """{"title":"T","asin":"1000000001"}""");

        await s.Lookup.FindAsync(Query(), CancellationToken.None);

        Assert.Contains("/books/1000000001", Assert.Single(s.Handler.Requests).RequestUri!.ToString());
    }

    [Fact]
    public async Task A_file_without_any_asin_works_with_no_request_at_all()
    {
        var s = Make(sidecar: """{"title":"Offline","series":["Test Saga #5"]}""");

        var book = await s.Lookup.FindAsync(Query(), CancellationToken.None);

        Assert.Equal("Offline", book!.Title);
        Assert.Null(book.Asin);
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task When_the_service_fails_the_file_is_still_used()
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, "{}"), SidecarJson);

        var book = await s.Lookup.FindAsync(Query(), CancellationToken.None);

        Assert.Equal("Test Saga Three", book!.Title);
        Assert.Null(book.Rating);
    }

    [Fact]
    public async Task No_file_and_no_asin_gives_nothing_and_makes_no_request()
    {
        var s = Make();

        Assert.Null(await s.Lookup.FindAsync(Query(), CancellationToken.None));
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task No_file_and_an_unknown_asin_gives_nothing()
    {
        var s = Make(h => h.Reply(HttpStatusCode.NotFound, "{}"));

        Assert.Null(await s.Lookup.FindAsync(Query(providerId: "B0TESTCCCC"), CancellationToken.None));
    }

    [Fact]
    public async Task With_files_switched_off_nothing_is_read()
    {
        var s = Make(sidecar: SidecarJson);

        Assert.Null(await s.Lookup.FindAsync(Query(useSidecar: false), CancellationToken.None));
        Assert.Empty(s.Reads);
    }

    private static readonly string AudibleProduct = Fixtures.Read("audible-product.json");
    private static readonly string AudibleSearch = Fixtures.Read("audible-search.json");

    private static Setup MakeWithAudible(Action<FakeHandler>? script = null, string? sidecar = null)
    {
        var handler = new FakeHandler();
        script?.Invoke(handler);
        var clock = new FakeClock();
        var http = new HttpClient(handler);
        var client = new AudnexusClient(
            http, new AudnexusClientOptions { MaxRetries = 0 }, new NoLimit(), new TimedCache<string, AudnexusParseResult>(() => clock.Now, 100), clock.Delay);
        var audibleOptions = new AudibleClientOptions { MaxRetries = 0 };
        var audible = new AudibleClient(http, () => audibleOptions, new NoLimit(), () => clock.Now, clock.Delay);
        var reads = new List<string>();
        var lookup = new BookLookup(client, path => path == SidecarPath ? sidecar : null, null, audible);
        return new Setup(lookup, handler, reads);
    }

    private static BookQuery SearchQuery(bool useAudible = true, string[]? authors = null, int? minutes = 1)
        => new(null, "Searchable Tale", null, BookPath, true)
        {
            UseAudible = useAudible,
            Authors = authors ?? new[] { "Search Author" },
            RuntimeMinutes = minutes,
        };

    private const string NoResults = "{\"products\":[],\"total_results\":0}";

    [Fact]
    public async Task A_search_that_finds_nothing_is_repeated_once_without_bracketed_phrases()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, NoResults).Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudnexusJson));
        var query = SearchQuery() with { Name = "Searchable Tale (A Full Cast Production) (Unabridged)" };

        var book = await s.Lookup.FindAsync(query, CancellationToken.None);

        Assert.NotNull(book);
        Assert.Contains("Full%20Cast", s.Handler.Requests[0].RequestUri!.Query);
        Assert.Contains("title=Searchable%20Tale&", s.Handler.Requests[1].RequestUri!.Query);
        Assert.Contains("/books/B0TESTSHRT", s.Handler.Requests[2].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_search_whose_results_do_not_fit_is_repeated_once_without_bracketed_phrases()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudnexusJson));
        var query = SearchQuery() with { Name = "Searchable Tale (A Full Cast Production)" };

        Assert.NotNull(await s.Lookup.FindAsync(query, CancellationToken.None));
        Assert.Contains("title=Searchable%20Tale&", s.Handler.Requests[1].RequestUri!.Query);
    }

    [Fact]
    public async Task A_number_in_the_name_that_no_store_knows_does_not_stop_the_title_search()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.NotFound, "{}").Reply(HttpStatusCode.NotFound, "{}").Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudnexusJson));
        var query = SearchQuery() with { Name = "Searchable Tale [0123456789]" };

        var book = await s.Lookup.FindAsync(query, CancellationToken.None);

        Assert.Equal("B0TESTSHRT", book!.Asin);
        Assert.Contains("/books/B0TESTSHRT", s.Handler.Requests[3].RequestUri!.ToString());
    }

    [Fact]
    public async Task A_search_that_finds_nothing_for_a_title_without_brackets_is_not_repeated()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, NoResults));

        Assert.Null(await s.Lookup.FindAsync(SearchQuery(), CancellationToken.None));
        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task A_book_without_an_asin_is_found_by_title_and_author_and_then_looked_up()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudnexusJson));

        var book = await s.Lookup.FindAsync(SearchQuery(), CancellationToken.None);

        Assert.NotNull(book);
        Assert.Contains("title=Searchable%20Tale", s.Handler.Requests[0].RequestUri!.Query);
        Assert.Contains("/books/B0TESTSHRT", s.Handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task With_audible_switched_off_there_is_no_search()
    {
        var s = MakeWithAudible();

        Assert.Null(await s.Lookup.FindAsync(SearchQuery(useAudible: false), CancellationToken.None));
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task Without_an_author_there_is_no_search()
    {
        var s = MakeWithAudible();

        Assert.Null(await s.Lookup.FindAsync(SearchQuery(authors: Array.Empty<string>()), CancellationToken.None));
        Assert.Empty(s.Handler.Requests);
    }

    [Fact]
    public async Task An_unclear_search_result_is_not_looked_up()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, AudibleSearch));

        Assert.Null(await s.Lookup.FindAsync(SearchQuery(minutes: null), CancellationToken.None));
        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task When_audnexus_has_no_book_audible_is_asked_if_switched_on()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.NotFound, "{}").Reply(HttpStatusCode.OK, AudibleProduct));

        var book = await s.Lookup.FindAsync(
            new BookQuery("B0TESTAUDB", "Name", null, BookPath, true) { UseAudible = true }, CancellationToken.None);

        Assert.Equal("Test Saga: The Second", book!.Title);
        Assert.Contains("api.audible.com", s.Handler.Requests[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task When_audnexus_has_no_book_and_audible_is_off_nothing_more_is_asked()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.NotFound, "{}"));

        Assert.Null(await s.Lookup.FindAsync(new BookQuery("B0TESTAUDB", "Name", null, BookPath, true), CancellationToken.None));
        Assert.Single(s.Handler.Requests);
    }

    private static readonly string StandaloneJson = Fixtures.Read("audnexus-book-standalone.json");

    private static BookQuery WithId(bool useAudible = true) => new("B0TESTBBBB", "Name", null, BookPath, true) { UseAudible = useAudible };

    [Fact]
    public async Task Audible_fills_what_audnexus_leaves_empty_and_audnexus_values_win()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, StandaloneJson).Reply(HttpStatusCode.OK, AudibleProduct));

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Equal("Standalone Tale", book!.Title);
        Assert.Equal("A standalone description.", book.Description);
        Assert.Equal(new[] { "Test Narrator One" }, book.Narrators);
        Assert.Equal("Test Saga", book.SeriesPrimary!.Name);
        Assert.Equal("Audible Test Publisher", book.Publisher);
        Assert.Equal(4.5m, book.Rating);
        Assert.Equal("B0TESTBBBB", book.Asin);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    // Complete in every other way, so only the series can be the reason to ask Audible.
    private static readonly string NoSeriesJson = string.Join("\n", AudnexusJson.Split('\n').Where(line => !line.Contains("\"series")));

    [Fact]
    public async Task Audible_is_asked_for_the_series_audnexus_does_not_have()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, NoSeriesJson).Reply(HttpStatusCode.OK, AudibleProduct));

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Equal("Test Saga", book!.SeriesPrimary!.Name);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task A_book_neither_service_puts_in_a_series_stays_without_one()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, NoSeriesJson).Reply(HttpStatusCode.OK, """{"product":{"asin":"B0TESTBBBB"}}"""));

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Null(book!.SeriesPrimary);
        Assert.Equal("Test Saga, Book 2", book.Title);
    }

    [Fact]
    public async Task Audible_is_asked_for_the_number_of_a_series_that_has_none()
    {
        var noNumber = AudnexusJson.Replace("\"position\"", "\"unused\"");
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, noNumber).Reply(HttpStatusCode.OK, AudibleProduct));

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.NotNull(book!.SeriesPrimary!.Position);
        Assert.Equal(2, s.Handler.Requests.Count);
    }

    [Fact]
    public async Task Audible_is_not_asked_when_nothing_is_missing()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, AudnexusJson));

        await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task With_audible_off_gaps_stay_empty()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, StandaloneJson));

        var book = await s.Lookup.FindAsync(WithId(useAudible: false), CancellationToken.None);

        Assert.Null(book!.SeriesPrimary);
        Assert.Single(s.Handler.Requests);
    }

    [Fact]
    public async Task If_audible_fails_the_other_sources_answer_is_kept()
    {
        var s = MakeWithAudible(h => h.Reply(HttpStatusCode.OK, StandaloneJson).Reply(HttpStatusCode.ServiceUnavailable, "{}"));

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Equal("Standalone Tale", book!.Title);
        Assert.Null(book.Publisher);
    }

    [Fact]
    public async Task The_users_file_still_wins_over_both_services()
    {
        var s = MakeWithAudible(
            h => h.Reply(HttpStatusCode.OK, StandaloneJson).Reply(HttpStatusCode.OK, AudibleProduct),
            """{"series":["My Saga #7"],"publisher":"My Publisher"}""");

        var book = await s.Lookup.FindAsync(WithId(), CancellationToken.None);

        Assert.Equal("My Saga", book!.SeriesPrimary!.Name);
        Assert.Equal("My Publisher", book.Publisher);
        Assert.Equal(4.5m, book.Rating);
    }

    [Fact]
    public async Task The_search_prefers_the_title_and_author_from_the_users_file()
    {
        var s = MakeWithAudible(
            h => h.Reply(HttpStatusCode.OK, """{"products":[],"total_results":0}"""),
            """{"title":"Title From File","authors":["Author From File"]}""");

        await s.Lookup.FindAsync(SearchQuery(), CancellationToken.None);

        var query = s.Handler.Requests[0].RequestUri!.Query;
        Assert.Contains("title=Title%20From%20File", query);
        Assert.Contains("author=Author%20From%20File", query);
    }

    [Fact]
    public async Task A_book_without_a_path_reads_no_file()
    {
        var s = Make(sidecar: SidecarJson);

        var book = await s.Lookup.FindAsync(new BookQuery(null, "Plain Name", null, null, true), CancellationToken.None);

        Assert.Null(book);
        Assert.Empty(s.Reads);
    }
}
