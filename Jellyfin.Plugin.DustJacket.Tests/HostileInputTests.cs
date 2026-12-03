using System.Net;
using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

/// <summary>What the plugin does with data from outside (a service, or a metadata.json file) that is huge, odd or meant to cause harm.</summary>
public class HostileInputTests
{
    private const string Huge = "99999999999999999999999999999";

    private static SourceBook Book(
        string? title = "T", string[]? authors = null, string[]? narrators = null, string? description = null, int? year = null,
        string? image = null, string[]? genres = null, SourceSeries? series = null, string? publisher = null, decimal? rating = null)
        => new("B0TESTAAAA", title, authors ?? Array.Empty<string>(), narrators ?? Array.Empty<string>(), description, year, null, null, image,
            genres ?? Array.Empty<string>(), series, null, publisher, rating);

    // ---- numbers too big to hold

    [Fact]
    public void A_position_too_big_to_hold_is_no_position_rather_than_an_error()
        => Assert.Null(SeriesTextParser.ParsePosition(Huge));

    [Fact]
    public void An_Audnexus_series_position_too_big_to_hold_keeps_the_series_without_a_position()
    {
        var result = AudnexusParser.Parse("{\"asin\":\"B0TESTAAAA\",\"title\":\"t\",\"seriesPrimary\":{\"name\":\"S\",\"position\":\"" + Huge + "\"}}");

        var series = result.Book!.SeriesPrimary!;
        Assert.Equal(("S", (decimal?)null), (series.Name, series.Position));
    }

    [Fact]
    public void A_metadata_file_series_number_too_big_to_hold_keeps_the_series_name()
    {
        var book = SidecarParser.Parse("{\"series\":[\"S #" + Huge + "\"]}");

        Assert.Equal("S", book!.SeriesPrimary!.Name);
        Assert.Null(book.SeriesPrimary.Position);
    }

    [Fact]
    public void An_Audible_sequence_too_big_to_hold_keeps_the_series_without_a_position()
    {
        var book = AudibleParser.ParseProduct(
            "{\"product\":{\"asin\":\"B0TESTAUDB\",\"title\":\"t\",\"series\":[{\"title\":\"S\",\"sequence\":\"" + Huge + "\"}]}}");

        Assert.Equal("S", book!.SeriesPrimary!.Name);
        Assert.Null(book.SeriesPrimary.Position);
    }

    // ---- text that takes very long to process

    [Fact]
    public void A_huge_summary_of_nothing_but_open_brackets_is_handled_quickly()
    {
        var work = Task.Run(() => HtmlText.ToPlain(new string('<', 5_000_000)));

        Assert.True(work.Wait(TimeSpan.FromSeconds(5)), "the cleaning is still running after 5 seconds");
    }

    [Fact]
    public void A_summary_is_cut_to_a_sane_length_before_it_is_cleaned()
    {
        var text = HtmlText.ToPlain("<p>" + new string('a', 1_000_000) + "</p>");

        Assert.True(text!.Length <= HtmlText.MaxInputLength);
    }

    // ---- answers that are too big

    private sealed class NoLimit : IRateLimiter
    {
        public Task WaitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static Task<HttpAnswer> Get(string body)
    {
        var handler = new FakeHandler().Reply(HttpStatusCode.OK, body);
        return PoliteGet.SendAsync(
            ServiceHttp.Create(handler), "https://example.invalid/", "test", new RetryPolicy(0, TimeSpan.Zero, TimeSpan.Zero),
            new NoLimit(), (_, _) => Task.CompletedTask, null, CancellationToken.None);
    }

    [Fact]
    public async Task An_answer_over_the_size_limit_is_a_failure_not_an_out_of_memory()
    {
        var answer = await Get(new string('x', (int)ServiceHttp.MaxResponseBytes + 1));

        Assert.Equal("NETWORK_ERROR", answer.Failure);
    }

    [Fact]
    public async Task An_answer_within_the_size_limit_is_read()
    {
        var answer = await Get(new string('x', 1_000_000));

        Assert.Null(answer.Failure);
        Assert.Equal(1_000_000, answer.Body.Length);
    }

    [Fact]
    public void The_shared_client_has_a_time_limit_too()
        => Assert.Equal(TimeSpan.FromSeconds(30), ServiceHttp.Create().Timeout);

    // ---- text that is stored in Jellyfin

    [Fact]
    public void Angle_brackets_are_removed_from_every_text_a_source_supplies()
    {
        var dirty = Book(
            title: "<b>Title</b>", authors: new[] { "A <i>uthor" }, narrators: new[] { "<N>" }, description: "Hello <img src=x onerror=alert(1)> there",
            genres: new[] { "<script>" }, series: new SourceSeries(null, "S<>", 1m), publisher: "P<b>").Cleaned();

        Assert.Equal("bTitle/b", dirty.Title);
        Assert.Equal("A iuthor", dirty.Authors.Single());
        Assert.Equal("N", dirty.Narrators.Single());
        Assert.Equal("Hello img src=x onerror=alert(1) there", dirty.Description);
        Assert.Equal("script", dirty.Genres.Single());
        Assert.Equal("S", dirty.SeriesPrimary!.Name);
        Assert.Equal("Pb", dirty.Publisher);
    }

    [Fact]
    public void A_series_name_made_only_of_brackets_is_no_series()
        => Assert.Null(Book(series: new SourceSeries(null, "<>", 1m)).Cleaned().SeriesPrimary);

    [Fact]
    public void Tag_like_text_that_only_appears_after_decoding_is_removed_too()
    {
        var description = HtmlText.ToPlain("<p>Fine</p>&lt;img src=x onerror=alert(1)&gt;");

        var cleaned = Book(description: description).Cleaned().Description!;

        Assert.DoesNotContain('<', cleaned);
        Assert.DoesNotContain('>', cleaned);
        Assert.StartsWith("Fine", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public void Control_characters_and_direction_overrides_are_removed_but_paragraphs_stay()
    {
        var cleaned = Book(title: "A\u0000B\u0007C\u202EDE", description: "One\r\n\r\nTwo\tthree\u0001").Cleaned();

        Assert.Equal("ABCDE", cleaned.Title);
        Assert.Equal("One\n\nTwo three", cleaned.Description);
    }

    [Fact]
    public void Text_is_cut_to_a_sane_length_and_lists_to_a_sane_count()
    {
        var cleaned = Book(
            title: new string('t', 5000), description: new string('d', 100_000), authors: Enumerable.Repeat("a", 500).ToArray(),
            genres: new[] { new string('g', 5000) }).Cleaned();

        Assert.Equal(500, cleaned.Title!.Length);
        Assert.Equal(20_000, cleaned.Description!.Length);
        Assert.Equal(100, cleaned.Authors.Count);
        Assert.Equal(500, cleaned.Genres.Single().Length);
    }

    [Fact]
    public void A_cut_never_splits_an_emoji()
    {
        var cleaned = Book(title: new string('a', 499) + "\U0001F600").Cleaned();

        Assert.Equal(499, cleaned.Title!.Length);
    }

    [Theory]
    [InlineData("https://example.invalid/cover.jpg", true)]
    [InlineData("http://example.invalid/cover.jpg", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("//example.invalid/cover.jpg", false)]
    [InlineData("cover.jpg", false)]
    [InlineData("", false)]
    public void Only_a_web_address_is_kept_as_a_cover_address(string url, bool kept)
        => Assert.Equal(kept ? url : null, Book(image: url).Cleaned().ImageUrl);

    [Fact]
    public void A_cover_address_over_2048_characters_is_dropped()
        => Assert.Null(Book(image: "https://example.invalid/" + new string('a', 2100)).Cleaned().ImageUrl);

    [Theory]
    [InlineData(999, null)]
    [InlineData(1000, 1000)]
    [InlineData(2026, 2026)]
    [InlineData(3000, null)]
    public void A_year_outside_1000_to_2999_is_dropped(int year, int? expected)
        => Assert.Equal(expected, Book(year: year).Cleaned().ReleaseYear);

    [Theory]
    [InlineData(-1.0, null)]
    [InlineData(0.0, 0.0)]
    [InlineData(5.0, 5.0)]
    [InlineData(5.1, null)]
    public void A_rating_outside_0_to_5_is_dropped(double rating, double? expected)
        => Assert.Equal((decimal?)expected, Book(rating: (decimal)rating).Cleaned().Rating);

    [Theory]
    [InlineData(-1.0, null)]
    [InlineData(0.0, 0.0)]
    [InlineData(3.5, 3.5)]
    [InlineData(100001.0, null)]
    public void A_series_position_outside_0_to_100000_is_dropped_but_the_series_stays(double position, double? expected)
    {
        var series = Book(series: new SourceSeries(null, "S", (decimal)position)).Cleaned().SeriesPrimary!;

        Assert.Equal("S", series.Name);
        Assert.Equal((decimal?)expected, series.Position);
    }

    [Fact]
    public void An_ordinary_book_is_left_exactly_as_it_was_and_keeps_where_each_detail_came_from()
    {
        var book = Book(
            title: "A Tale", authors: new[] { "Ann Author" }, narrators: new[] { "Nick Narrator" }, description: "Line one.\n\nLine two.", year: 2001,
            image: "https://example.invalid/c.jpg", genres: new[] { "Fantasy" }, series: new SourceSeries("B0TESTSERI", "Saga", 2.5m),
            publisher: "Publisher", rating: 4.5m).From(DataSource.Audnexus);

        var cleaned = book.Cleaned();

        Assert.Equal(book.Origins, cleaned.Origins);
        Assert.Equal(
            (book.Asin, book.Title, book.Description, book.ReleaseYear, book.ImageUrl, book.SeriesPrimary, book.Publisher, book.Rating),
            (cleaned.Asin, cleaned.Title, cleaned.Description, cleaned.ReleaseYear, cleaned.ImageUrl, cleaned.SeriesPrimary, cleaned.Publisher, cleaned.Rating));
        Assert.Equal(book.Authors, cleaned.Authors);
        Assert.Equal(book.Narrators, cleaned.Narrators);
        Assert.Equal(book.Genres, cleaned.Genres);
    }

    // ---- the lookup cleans every source

    [Fact]
    public async Task The_lookup_cleans_a_metadata_file_and_a_service_answer()
    {
        const string file = "{\"asin\":\"B0TESTAAAA\",\"publisher\":\"File <b>Publisher\",\"description\":\"File <i>text\"}";
        var handler = new FakeHandler().Reply(
            HttpStatusCode.OK, "{\"asin\":\"B0TESTAAAA\",\"title\":\"t\",\"genres\":[{\"name\":\"<u>Genre\"}],\"summary\":\"<p>Hi</p>\"}");
        var clock = new FakeClock();
        var client = new AudnexusClient(
            ServiceHttp.Create(handler), new AudnexusClientOptions { MaxRetries = 0 }, new NoLimit(),
            new TimedCache<string, AudnexusParseResult>(() => clock.Now, 10), clock.Delay);
        var lookup = new BookLookup(client, _ => file);

        var book = await lookup.FindAsync(new BookQuery("B0TESTAAAA", "n", null, Path.Combine("media", "b", "b.m4b"), true), CancellationToken.None);

        Assert.Equal("File bPublisher", book!.Publisher);
        Assert.Equal("File itext", book.Description);
        Assert.Equal("uGenre", book.Genres.Single());
    }
}
