using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class MetadataMapperTests
{
    private static SourceBook Book(
        SourceSeries? primary = null,
        SourceSeries? secondary = null,
        string[]? authors = null,
        string[]? narrators = null,
        string? description = "A short plain description.",
        string[]? genres = null,
        string? publisher = "Test Publisher",
        decimal? rating = 4.5m) => new(
            "B0TESTAAAA",
            "Test Saga, Book 2",
            authors ?? new[] { "Test Author One" },
            narrators ?? new[] { "Test Narrator One" },
            description,
            2001,
            "0000000000",
            "english",
            "https://example.invalid/cover.jpg",
            genres ?? new[] { "Fantasy" },
            primary,
            secondary,
            publisher,
            rating);

    [Fact]
    public void A_series_book_maps_every_field()
    {
        var mapped = MetadataMapper.Map(Book(primary: new SourceSeries("B0TESTSER1", "Test Saga", 2m)));

        Assert.Equal("B0TESTAAAA", mapped.Asin);
        Assert.Equal(2, mapped.IndexNumber);
        Assert.Equal("Test Saga", mapped.SeriesName);
        Assert.Equal(2m, mapped.SeriesPosition);
        Assert.Equal(new[] { "Series: Test Saga", "Series Position: 2" }, mapped.Tags);
        Assert.Equal("A short plain description.", mapped.Overview);
        Assert.Equal(2001, mapped.ProductionYear);
        Assert.Equal(new[] { "Fantasy" }, mapped.Genres);
        Assert.Equal("https://example.invalid/cover.jpg", mapped.ImageUrl);
    }

    [Fact]
    public void A_book_with_no_asin_maps_with_no_asin()
    {
        var mapped = MetadataMapper.Map(Book() with { Asin = null });

        Assert.Null(mapped.Asin);
    }

    [Fact]
    public void The_publisher_becomes_the_studio()
    {
        Assert.Equal(new[] { "Test Publisher" }, MetadataMapper.Map(Book()).Studios);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_publisher_gives_no_studio(string? publisher)
    {
        Assert.Empty(MetadataMapper.Map(Book(publisher: publisher)).Studios);
    }

    [Theory]
    [InlineData(4.5, 9.0)]
    [InlineData(5, 10.0)]
    [InlineData(4.25, 8.5)]
    [InlineData(3.74, 7.5)]
    [InlineData(0.5, 1.0)]
    public void The_five_star_rating_is_doubled_to_jellyfins_ten_point_scale_and_rounded_to_one_decimal(double stars, double expected)
    {
        Assert.Equal((float)expected, MetadataMapper.Map(Book(rating: (decimal)stars)).CommunityRating);
    }

    [Fact]
    public void No_rating_gives_no_community_rating()
    {
        Assert.Null(MetadataMapper.Map(Book(rating: null)).CommunityRating);
    }

    [Fact]
    public void A_half_book_keeps_its_exact_position_in_the_tag_and_the_whole_part_as_index()
    {
        var mapped = MetadataMapper.Map(Book(primary: new SourceSeries(null, "Test Saga", 3.5m)));

        Assert.Equal(3, mapped.IndexNumber);
        Assert.Equal(3.5m, mapped.SeriesPosition);
        Assert.Contains("Series Position: 3.5", mapped.Tags);
    }

    [Fact]
    public void A_standalone_book_has_no_series_fields()
    {
        var mapped = MetadataMapper.Map(Book());

        Assert.Null(mapped.IndexNumber);
        Assert.Null(mapped.SeriesName);
        Assert.Null(mapped.SeriesPosition);
        Assert.Empty(mapped.Tags);
    }

    [Fact]
    public void A_series_without_a_position_gives_the_name_tag_and_no_index()
    {
        var mapped = MetadataMapper.Map(Book(primary: new SourceSeries(null, "Test Saga", null)));

        Assert.Equal("Test Saga", mapped.SeriesName);
        Assert.Null(mapped.IndexNumber);
        Assert.Equal(new[] { "Series: Test Saga" }, mapped.Tags);
    }

    [Fact]
    public void The_secondary_series_is_never_used_as_the_series()
    {
        var mapped = MetadataMapper.Map(Book(secondary: new SourceSeries("B0TESTSER2", "Test Collection", 1m)));

        Assert.Null(mapped.SeriesName);
        Assert.Empty(mapped.Tags);
    }

    [Fact]
    public void Authors_come_before_narrators_and_each_has_its_role()
    {
        var mapped = MetadataMapper.Map(Book(authors: new[] { "Author A", "Author B" }, narrators: new[] { "Narrator A" }));

        Assert.Equal(
            new[]
            {
                new PersonRef("Author A", PersonRole.Author),
                new PersonRef("Author B", PersonRole.Author),
                new PersonRef("Narrator A", PersonRole.Narrator),
            },
            mapped.People);
    }

    [Fact]
    public void A_name_repeated_within_one_role_is_listed_once_ignoring_case()
    {
        var mapped = MetadataMapper.Map(Book(authors: new[] { "Author A", "author a" }, narrators: Array.Empty<string>()));

        Assert.Single(mapped.People);
    }

    [Fact]
    public void Someone_who_is_both_author_and_narrator_is_listed_in_both_roles()
    {
        var mapped = MetadataMapper.Map(Book(authors: new[] { "Same Person" }, narrators: new[] { "Same Person" }));

        Assert.Equal(2, mapped.People.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_description_gives_no_overview(string? description)
    {
        Assert.Null(MetadataMapper.Map(Book(description: description)).Overview);
    }

    [Fact]
    public void Text_is_trimmed()
    {
        var mapped = MetadataMapper.Map(Book(description: "  padded  ", genres: new[] { " Fantasy " }));

        Assert.Equal("padded", mapped.Overview);
        Assert.Equal(new[] { "Fantasy" }, mapped.Genres);
    }
}
