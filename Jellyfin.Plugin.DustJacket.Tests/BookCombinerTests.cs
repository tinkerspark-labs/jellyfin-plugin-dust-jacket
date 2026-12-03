using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class BookCombinerTests
{
    private static SourceBook Book(
        string? asin = null,
        string? title = null,
        string[]? authors = null,
        string[]? narrators = null,
        string? description = null,
        int? year = null,
        string[]? genres = null,
        SourceSeries? primary = null,
        string? publisher = null,
        decimal? rating = null,
        string? image = null) => new(
            asin, title, authors ?? Array.Empty<string>(), narrators ?? Array.Empty<string>(), description, year, null, null, image,
            genres ?? Array.Empty<string>(), primary, null, publisher, rating);

    [Fact]
    public void The_preferred_sources_values_win()
    {
        var mine = Book("B0TESTAAAA", "Mine", new[] { "My Author" }, new[] { "My Narrator" }, "My text", 2000, new[] { "My Genre" }, new SourceSeries(null, "Mine Saga", 1m), "Mine Pub");
        var other = Book("B0TESTBBBB", "Other", new[] { "Other Author" }, new[] { "Other Narrator" }, "Other text", 1999, new[] { "Other Genre" }, new SourceSeries(null, "Other Saga", 2m), "Other Pub");

        var result = BookCombiner.Combine(mine, other);

        Assert.Equal("B0TESTAAAA", result.Asin);
        Assert.Equal("Mine", result.Title);
        Assert.Equal(new[] { "My Author" }, result.Authors);
        Assert.Equal(new[] { "My Narrator" }, result.Narrators);
        Assert.Equal("My text", result.Description);
        Assert.Equal(2000, result.ReleaseYear);
        Assert.Equal(new[] { "My Genre" }, result.Genres);
        Assert.Equal("Mine Saga", result.SeriesPrimary!.Name);
        Assert.Equal("Mine Pub", result.Publisher);
    }

    [Fact]
    public void Gaps_are_filled_from_the_other_source()
    {
        var mine = Book(title: "Mine", description: "  ");
        var other = Book("B0TESTBBBB", authors: new[] { "Other Author" }, narrators: new[] { "Other Narrator" }, description: "Other text", year: 1999,
            genres: new[] { "Other Genre" }, primary: new SourceSeries(null, "Other Saga", 2m), publisher: "Other Pub", rating: 4.5m, image: "https://example.invalid/c.jpg");

        var result = BookCombiner.Combine(mine, other);

        Assert.Equal("B0TESTBBBB", result.Asin);
        Assert.Equal("Mine", result.Title);
        Assert.Equal(new[] { "Other Author" }, result.Authors);
        Assert.Equal(new[] { "Other Narrator" }, result.Narrators);
        Assert.Equal("Other text", result.Description);
        Assert.Equal(1999, result.ReleaseYear);
        Assert.Equal(new[] { "Other Genre" }, result.Genres);
        Assert.Equal("Other Saga", result.SeriesPrimary!.Name);
        Assert.Equal("Other Pub", result.Publisher);
        Assert.Equal(4.5m, result.Rating);
        Assert.Equal("https://example.invalid/c.jpg", result.ImageUrl);
    }

    [Fact]
    public void A_series_without_a_number_borrows_the_number_from_the_same_series_in_the_other_source()
    {
        var mine = Book(primary: new SourceSeries(null, "test saga", null));
        var other = Book(primary: new SourceSeries("B0TESTSER1", "Test Saga", 3.5m));

        var result = BookCombiner.Combine(mine, other);

        Assert.Equal("test saga", result.SeriesPrimary!.Name);
        Assert.Equal(3.5m, result.SeriesPrimary.Position);
    }

    [Fact]
    public void A_number_is_never_borrowed_from_a_different_series()
    {
        var mine = Book(primary: new SourceSeries(null, "My Saga", null));
        var other = Book(primary: new SourceSeries(null, "Other Saga", 3m));

        Assert.Null(BookCombiner.Combine(mine, other).SeriesPrimary!.Position);
    }

    [Fact]
    public void With_no_other_source_the_preferred_book_is_unchanged()
    {
        var mine = Book("B0TESTAAAA", "Mine");

        Assert.Equal(mine, BookCombiner.Combine(mine, null));
    }
}
