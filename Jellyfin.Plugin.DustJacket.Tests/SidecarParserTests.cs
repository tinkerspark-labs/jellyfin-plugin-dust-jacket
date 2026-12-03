using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SidecarParserTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static SourceBook Parse(string json) => Assert.IsType<SourceBook>(SidecarParser.Parse(json));

    [Fact]
    public void A_full_file_is_read()
    {
        var book = Parse(Fixture("sidecar-full.json"));

        Assert.Equal("B0TESTSIDE", book.Asin);
        Assert.Equal("Test Saga Three", book.Title);
        Assert.Equal(new[] { "Sidecar Author" }, book.Authors);
        Assert.Equal(new[] { "Sidecar Narrator" }, book.Narrators);
        Assert.Equal("A description from the file.", book.Description);
        Assert.Equal(2004, book.ReleaseYear);
        Assert.Equal("1111111111", book.Isbn);
        Assert.Equal("English", book.Language);
        Assert.Equal(new[] { "Sidecar Genre" }, book.Genres);
        Assert.Equal("Sidecar Publisher", book.Publisher);
        Assert.Null(book.Rating);
        Assert.Null(book.ImageUrl);
        Assert.Equal("Test Saga", book.SeriesPrimary!.Name);
        Assert.Equal(3m, book.SeriesPrimary.Position);
        Assert.Equal("Test Collection", book.SeriesSecondary!.Name);
    }

    [Theory]
    [InlineData("Test Saga", "Test Saga", null)]
    [InlineData("Test Saga #3.5", "Test Saga", 3.5)]
    [InlineData("Test Saga #1a", "Test Saga", null)]
    [InlineData("Test Saga #1-3", "Test Saga", null)]
    [InlineData("Agent #7 Files", "Agent #7 Files", null)]
    [InlineData("Part #1 #2", "Part #1", 2.0)]
    public void Series_text_follows_the_files_own_name_hash_number_form(string text, string name, double? position)
    {
        var book = Parse("{\"series\":[\"" + text + "\"]}");

        Assert.Equal(name, book.SeriesPrimary!.Name);
        Assert.Equal(position is null ? null : (decimal?)position.Value, book.SeriesPrimary.Position);
    }

    [Theory]
    [InlineData("\"publishedYear\":2004", 2004)]
    [InlineData("\"publishedYear\":\"2004\"", 2004)]
    [InlineData("\"publishedYear\":null,\"publishedDate\":\"2005-06-07\"", 2005)]
    [InlineData("\"publishedDate\":\"2006\"", 2006)]
    public void The_year_comes_from_the_year_or_else_the_date(string fields, int year)
    {
        Assert.Equal(year, Parse("{\"title\":\"T\"," + fields + "}").ReleaseYear);
    }

    [Theory]
    [InlineData("\"publishedYear\":\"unknown\"")]
    [InlineData("\"publishedYear\":\"0\"")]
    [InlineData("\"publishedYear\":\"99999\"")]
    public void A_year_that_makes_no_sense_is_ignored(string fields)
    {
        Assert.Null(Parse("{\"title\":\"T\"," + fields + "}").ReleaseYear);
    }

    [Theory]
    [InlineData("123456789")]
    [InlineData("not an asin")]
    [InlineData("")]
    public void An_asin_that_is_not_valid_is_ignored(string asin)
    {
        Assert.Null(Parse("{\"title\":\"T\",\"asin\":\"" + asin + "\"}").Asin);
    }

    [Fact]
    public void An_all_digit_asin_is_accepted()
    {
        Assert.Equal("1000000001", Parse("{\"title\":\"T\",\"asin\":\"1000000001\"}").Asin);
    }

    [Fact]
    public void The_old_layout_with_a_nested_metadata_object_is_read()
    {
        var book = Parse("""{"metadata":{"title":"Old Layout","series":["Test Saga #2"],"narrators":["N"]}}""");

        Assert.Equal("Old Layout", book.Title);
        Assert.Equal(2m, book.SeriesPrimary!.Position);
        Assert.Equal(new[] { "N" }, book.Narrators);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"tags\":[\"only a tag\"],\"chapters\":[]}")]
    public void An_unreadable_or_empty_file_gives_nothing_and_never_throws(string json)
    {
        Assert.Null(SidecarParser.Parse(json));
    }

    [Fact]
    public void Values_of_the_wrong_kind_are_ignored_without_failing()
    {
        var book = Parse("""{"title":"T","authors":"not a list","narrators":[1,"Real"],"series":{"name":"x"},"genres":null}""");

        Assert.Empty(book.Authors);
        Assert.Equal(new[] { "Real" }, book.Narrators);
        Assert.Null(book.SeriesPrimary);
        Assert.Empty(book.Genres);
    }
}
