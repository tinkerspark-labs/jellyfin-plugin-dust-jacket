using System.Net;
using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class ProvenanceTests
{
    private static SourceBook Book(string[]? narrators = null, string? description = null, string? publisher = null, decimal? rating = null,
        SourceSeries? series = null, string? image = null, int? year = null, string[]? genres = null)
        => new(null, "T", Array.Empty<string>(), narrators ?? Array.Empty<string>(), description, year, null, null, image,
            genres ?? Array.Empty<string>(), series, null, publisher, rating);

    [Fact]
    public void A_book_from_one_source_credits_every_detail_it_has_and_no_other()
    {
        var book = Book(new[] { "N" }, "Text", series: new SourceSeries(null, "S", 1m), year: 2000).From(DataSource.Audnexus);

        Assert.Equal(
            new[] { BookDetail.Series, BookDetail.Narrator, BookDetail.Summary, BookDetail.Year },
            book.Origins.Keys.OrderBy(k => k));
        Assert.All(book.Origins.Values, source => Assert.Equal(DataSource.Audnexus, source));
    }

    [Fact]
    public void Blank_values_are_not_credited_to_anyone()
    {
        var book = Book(description: "  ", publisher: "", image: " ").From(DataSource.YourFiles);

        Assert.Empty(book.Origins);
    }

    [Fact]
    public void Each_detail_of_a_combined_book_carries_the_winners_source()
    {
        var file = Book(new[] { "File Narrator" }).From(DataSource.YourFiles);
        var audnexus = Book(new[] { "Other" }, "Audnexus text", rating: 4m).From(DataSource.Audnexus);
        var audible = Book(description: "Audible text", publisher: "P", image: "https://example.invalid/c.jpg", genres: new[] { "G" }).From(DataSource.Audible);

        var combined = BookCombiner.Combine(BookCombiner.Combine(file, audnexus), audible);

        Assert.Equal(DataSource.YourFiles, combined.Origins[BookDetail.Narrator]);
        Assert.Equal(DataSource.Audnexus, combined.Origins[BookDetail.Summary]);
        Assert.Equal(DataSource.Audnexus, combined.Origins[BookDetail.Rating]);
        Assert.Equal(DataSource.Audible, combined.Origins[BookDetail.Publisher]);
        Assert.Equal(DataSource.Audible, combined.Origins[BookDetail.Cover]);
        Assert.Equal(DataSource.Audible, combined.Origins[BookDetail.Genres]);
    }

    [Fact]
    public void A_series_number_borrowed_from_another_source_still_credits_the_series_to_the_names_source()
    {
        var file = Book(series: new SourceSeries(null, "Saga", null)).From(DataSource.YourFiles);
        var audnexus = Book(series: new SourceSeries(null, "Saga", 2m)).From(DataSource.Audnexus);

        Assert.Equal(DataSource.YourFiles, BookCombiner.Combine(file, audnexus).Origins[BookDetail.Series]);
    }

    private static readonly string AudnexusJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "audnexus-book-standalone.json"));
    private static readonly string AudibleSearch = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "audible-search.json"));
    private static readonly string AudibleProduct = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "audible-product.json"));
    private static readonly string BookPath = Path.Combine("media", "Author", "Book", "Book.m4b");

    private sealed class NoLimit : IRateLimiter
    {
        public Task WaitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static (BookLookup Lookup, FakeHandler Handler) Make(Action<FakeHandler> script, string? sidecar = null)
    {
        var handler = new FakeHandler();
        script(handler);
        var clock = new FakeClock();
        var http = new HttpClient(handler);
        var audnexus = new AudnexusClient(
            http, new AudnexusClientOptions { MaxRetries = 0 }, new NoLimit(), new TimedCache<string, AudnexusParseResult>(() => clock.Now, 100), clock.Delay);
        var options = new AudibleClientOptions { MaxRetries = 0 };
        var audible = new AudibleClient(http, () => options, new NoLimit(), () => clock.Now, clock.Delay);
        return (new BookLookup(audnexus, _ => sidecar, null, audible), handler);
    }

    private static BookQuery Query(string? providerId = null, string? path = null, bool useAudible = false)
        => new(providerId, "Searchable Tale", null, path ?? BookPath, true)
        {
            UseAudible = useAudible,
            Authors = new[] { "Search Author" },
            RuntimeMinutes = 1,
        };

    [Fact]
    public async Task The_lookup_says_which_source_gave_each_detail()
    {
        var (lookup, _) = Make(
            h => h.Reply(HttpStatusCode.OK, AudnexusJson).Reply(HttpStatusCode.OK, AudibleProduct),
            """{"publisher":"My Publisher"}""");

        var book = await lookup.FindAsync(Query("B0TESTBBBB", useAudible: true), CancellationToken.None);

        Assert.Equal(DataSource.YourFiles, book!.Origins[BookDetail.Publisher]);
        Assert.Equal(DataSource.Audnexus, book.Origins[BookDetail.Summary]);
        Assert.Equal(DataSource.Audible, book.Origins[BookDetail.Series]);
    }

    [Fact]
    public async Task An_id_already_on_the_book_is_credited_to_nobody()
    {
        var (lookup, _) = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson));

        var book = await lookup.FindAsync(Query("B0TESTBBBB"), CancellationToken.None);

        Assert.False(book!.Origins.ContainsKey(BookDetail.AudibleId));
    }

    [Theory]
    [InlineData("path")]
    [InlineData("file")]
    public async Task An_id_from_the_path_or_the_users_file_is_credited_to_your_files(string from)
    {
        var path = from == "path" ? Path.Combine("media", "Book [B0TESTBBBB]", "Book.m4b") : BookPath;
        var (lookup, _) = Make(h => h.Reply(HttpStatusCode.OK, AudnexusJson), from == "file" ? """{"asin":"B0TESTBBBB"}""" : null);

        var book = await lookup.FindAsync(Query(path: path), CancellationToken.None);

        Assert.Equal(DataSource.YourFiles, book!.Origins[BookDetail.AudibleId]);
    }

    [Fact]
    public async Task An_id_found_by_search_is_credited_to_audible_search()
    {
        var (lookup, _) = Make(h => h.Reply(HttpStatusCode.OK, AudibleSearch).Reply(HttpStatusCode.OK, AudnexusJson).Reply(HttpStatusCode.OK, AudibleProduct));

        var book = await lookup.FindAsync(Query(useAudible: true), CancellationToken.None);

        Assert.Equal(DataSource.AudibleSearch, book!.Origins[BookDetail.AudibleId]);
    }
}
