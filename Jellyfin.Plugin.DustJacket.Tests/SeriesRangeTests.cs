using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesRangeTests
{
    [Theory]
    [InlineData("1-3", 1.0, 3.0)]
    [InlineData("1 - 3", 1.0, 3.0)]
    [InlineData("1\u20133", 1.0, 3.0)]
    [InlineData("0.5-2", 0.5, 2.0)]
    [InlineData("4", 4.0, null)]
    [InlineData("3-3", 3.0, null)]
    [InlineData("5-2", 5.0, null)]
    public void A_range_gives_the_first_and_last_book(string text, double first, double? last)
    {
        var (start, end) = SeriesTextParser.ParseRange(text);

        Assert.Equal((decimal)first, start);
        Assert.Equal(last is null ? null : (decimal)last, end);
    }

    [Theory]
    [InlineData("one-three")]
    [InlineData("1-")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_gives_no_position(string? text) => Assert.Equal((null, null), SeriesTextParser.ParseRange(text));

    [Fact]
    public void Series_text_with_a_range_keeps_both_ends()
    {
        var series = SeriesTextParser.Parse("Test Saga #1-3");

        Assert.Equal(new SeriesRef("Test Saga", 1m, 3m), series);
    }

    [Fact]
    public void A_collection_writes_the_first_position_and_an_end_tag()
    {
        var tags = SeriesTags.Build(new SeriesRef("Test Saga", 1m, 3m));

        Assert.Equal(new[] { "Series: Test Saga", "Series Position: 1", "Series Position End: 3" }, tags);
        Assert.Equal(1m, SeriesTags.ReadPosition(tags));
        Assert.Equal(3m, SeriesTags.ReadPositionEnd(tags));
        Assert.False(SeriesTags.HasConflicts(tags));
    }

    [Fact]
    public void A_single_book_has_no_end_tag()
        => Assert.Equal(new[] { "Series: Test Saga", "Series Position: 4" }, SeriesTags.Build(new SeriesRef("Test Saga", 4m, 4m)));

    [Fact]
    public void A_refresh_replaces_an_old_end_tag_and_keeps_the_users_tags()
    {
        var result = SeriesTags.Replace(new[] { "mine", "Series: Test Saga", "Series Position: 1", "Series Position End: 3" }, new SeriesRef("Test Saga", 4m));

        Assert.Equal(new[] { "mine", "Series: Test Saga", "Series Position: 4" }, result);
    }

    [Fact]
    public void Two_different_end_tags_are_a_conflict()
        => Assert.True(SeriesTags.HasConflicts(new[] { "Series: A", "Series Position: 1", "Series Position End: 3", "Series Position End: 4" }));

    [Fact]
    public void A_range_in_a_source_reaches_the_stored_book()
    {
        var source = new SourceBook("B0TESTAAAA", "Test Saga Collection", new[] { "A" }, Array.Empty<string>(), null, null, null, null, null,
            Array.Empty<string>(), new SourceSeries(null, "Test Saga", 1m, 3m), null, null, null);
        var mapped = MetadataMapper.Map(source);

        Assert.Equal(1, mapped.IndexNumber);
        Assert.Equal(3m, mapped.SeriesPositionEnd);
        Assert.Contains("Series Position End: 3", mapped.Tags);
    }
}
