using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AudnexusParserTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void A_series_book_is_parsed_with_all_fields()
    {
        var result = AudnexusParser.Parse(Fixture("audnexus-book-series.json"));

        Assert.Null(result.Error);
        var book = Assert.IsType<SourceBook>(result.Book);
        Assert.Equal("B0TESTAAAA", book.Asin);
        Assert.Equal("Test Saga, Book 2", book.Title);
        Assert.Equal(new[] { "Test Author One" }, book.Authors);
        Assert.Equal(new[] { "Test Narrator One", "Test Narrator Two" }, book.Narrators);
        Assert.Equal("A short plain description.", book.Description);
        Assert.Equal(2001, book.ReleaseYear);
        Assert.Equal("0000000000", book.Isbn);
        Assert.Equal("english", book.Language);
        Assert.Equal("https://example.invalid/cover.jpg", book.ImageUrl);
        Assert.Equal(new[] { "Fantasy" }, book.Genres);
        Assert.Equal("Test Publisher", book.Publisher);
        Assert.Equal(4.5m, book.Rating);
        Assert.NotNull(book.SeriesPrimary);
        Assert.Equal("Test Saga", book.SeriesPrimary!.Name);
        Assert.Equal(2m, book.SeriesPrimary.Position);
        Assert.Equal("B0TESTSER1", book.SeriesPrimary.Asin);
        Assert.NotNull(book.SeriesSecondary);
        Assert.Equal("Test Collection", book.SeriesSecondary!.Name);
    }

    [Fact]
    public void A_book_with_no_series_has_null_series()
    {
        var result = AudnexusParser.Parse(Fixture("audnexus-book-standalone.json"));

        var book = Assert.IsType<SourceBook>(result.Book);
        Assert.Null(book.SeriesPrimary);
        Assert.Null(book.SeriesSecondary);
        Assert.Equal("Standalone Tale", book.Title);
    }

    [Fact]
    public void A_book_without_publisher_or_rating_has_none()
    {
        var book = AudnexusParser.Parse(Fixture("audnexus-book-standalone.json")).Book!;

        Assert.Null(book.Publisher);
        Assert.Null(book.Rating);
    }

    [Theory]
    [InlineData("\"4\"", 4)]
    [InlineData("4", 4)]
    [InlineData("\"3.75\"", 3.75)]
    [InlineData("5", 5)]
    public void A_rating_is_read_as_text_or_number(string value, double expected)
    {
        var json = "{\"asin\":\"B0TESTAAAA\",\"title\":\"T\",\"rating\":" + value + "}";
        Assert.Equal((decimal)expected, AudnexusParser.Parse(json).Book!.Rating);
    }

    [Theory]
    [InlineData("\"abc\"")]
    [InlineData("\"\"")]
    [InlineData("0")]
    [InlineData("\"0.0\"")]
    [InlineData("7")]
    [InlineData("-1")]
    [InlineData("null")]
    public void A_rating_that_is_not_between_above_zero_and_five_is_ignored(string value)
    {
        var json = "{\"asin\":\"B0TESTAAAA\",\"title\":\"T\",\"rating\":" + value + "}";
        Assert.Null(AudnexusParser.Parse(json).Book!.Rating);
    }

    [Fact]
    public void Genres_of_type_tag_are_not_genres()
    {
        var book = AudnexusParser.Parse(Fixture("audnexus-book-series.json")).Book!;
        Assert.DoesNotContain("Test Tag", book.Genres);
    }

    [Fact]
    public void An_error_body_is_returned_as_an_error_with_its_code()
    {
        var result = AudnexusParser.Parse(Fixture("audnexus-error-region.json"));

        Assert.Null(result.Book);
        Assert.NotNull(result.Error);
        Assert.Equal("REGION_UNAVAILABLE", result.Error!.Code);
    }

    [Fact]
    public void A_rate_limit_error_carries_the_retry_delay()
    {
        var result = AudnexusParser.Parse(Fixture("audnexus-error-ratelimit.json"));

        Assert.Equal("RATE_LIMIT_EXCEEDED", result.Error!.Code);
        Assert.Equal(60, result.Error.RetryAfterSeconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Unusable_input_gives_an_error_and_never_throws(string json)
    {
        var result = AudnexusParser.Parse(json);

        Assert.Null(result.Book);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void A_series_position_given_as_a_number_instead_of_a_string_is_accepted()
    {
        const string json = """{"asin":"B0TESTAAAA","title":"T","seriesPrimary":{"name":"S","position":4}}""";
        var book = AudnexusParser.Parse(json).Book!;
        Assert.Equal(4m, book.SeriesPrimary!.Position);
    }

    [Fact]
    public void A_series_with_a_position_that_is_not_a_number_keeps_the_name_and_no_position()
    {
        const string json = """{"asin":"B0TESTAAAA","title":"T","seriesPrimary":{"name":"S","position":"one"}}""";
        var book = AudnexusParser.Parse(json).Book!;
        Assert.Equal("S", book.SeriesPrimary!.Name);
        Assert.Null(book.SeriesPrimary.Position);
    }

    [Fact]
    public void A_series_position_that_is_a_range_gives_the_first_and_last_book()
    {
        const string json = """{"asin":"B0TESTAAAA","title":"T","seriesPrimary":{"name":"S","position":"1-3"}}""";
        var series = AudnexusParser.Parse(json).Book!.SeriesPrimary!;
        Assert.Equal(1m, series.Position);
        Assert.Equal(3m, series.PositionEnd);
    }

    [Fact]
    public void A_series_entry_without_a_name_is_ignored()
    {
        const string json = """{"asin":"B0TESTAAAA","title":"T","seriesPrimary":{"position":"1"}}""";
        Assert.Null(AudnexusParser.Parse(json).Book!.SeriesPrimary);
    }
}
