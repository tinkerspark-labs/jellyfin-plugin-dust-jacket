using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesTagsTests
{
    [Fact]
    public void A_series_with_a_whole_position_gives_a_name_tag_and_a_position_tag()
    {
        var tags = SeriesTags.Build(new SeriesRef("Test Saga", 3m));
        Assert.Equal(new[] { "Series: Test Saga", "Series Position: 3" }, tags);
    }

    [Theory]
    [InlineData(3.5, "Series Position: 3.5")]
    [InlineData(3.50, "Series Position: 3.5")]
    [InlineData(3.0, "Series Position: 3")]
    [InlineData(0.5, "Series Position: 0.5")]
    [InlineData(12, "Series Position: 12")]
    public void A_position_is_written_exactly_and_without_trailing_zeros(double position, string expected)
    {
        var tags = SeriesTags.Build(new SeriesRef("Test Saga", (decimal)position));
        Assert.Equal(expected, tags[1]);
    }

    [Fact]
    public void A_series_without_a_position_gives_only_the_name_tag()
    {
        Assert.Equal(new[] { "Series: Test Saga" }, SeriesTags.Build(new SeriesRef("Test Saga", null)));
    }

    [Fact]
    public void No_series_gives_no_tags()
    {
        Assert.Empty(SeriesTags.Build(null));
    }

    [Theory]
    [InlineData("Series Position: 3.5", 3.5)]
    [InlineData("Series Position: 3", 3)]
    [InlineData("  Series Position:  4 ", 4)]
    public void A_position_tag_can_be_read_back(string tag, double expected)
    {
        Assert.Equal((decimal)expected, SeriesTags.ReadPosition(new[] { "other", tag }));
    }

    [Theory]
    [InlineData("Series Position: abc")]
    [InlineData("Series Position: 1-3")]
    [InlineData("Series: Test Saga")]
    public void Anything_that_is_not_a_clean_position_tag_reads_as_no_position(string tag)
    {
        Assert.Null(SeriesTags.ReadPosition(new[] { tag }));
    }

    [Fact]
    public void Replacing_swaps_the_plugins_old_series_tags_and_keeps_the_users_tags()
    {
        var existing = new[] { "favourite", "Series: Old Name", "Series Position: 9", "to-read" };

        var result = SeriesTags.Replace(existing, new SeriesRef("Test Saga", 3.5m));

        Assert.Equal(new[] { "favourite", "to-read", "Series: Test Saga", "Series Position: 3.5" }, result);
    }

    [Fact]
    public void Replacing_with_no_series_removes_the_plugins_tags_only()
    {
        var result = SeriesTags.Replace(new[] { "favourite", "Series: Old Name", "Series Position: 9" }, null);

        Assert.Equal(new[] { "favourite" }, result);
    }

    [Fact]
    public void Replacing_twice_gives_the_same_result()
    {
        var series = new SeriesRef("Test Saga", 2m);
        var once = SeriesTags.Replace(new[] { "favourite" }, series);
        var twice = SeriesTags.Replace(once, series);
        Assert.Equal(once, twice);
    }

    [Fact]
    public void One_name_and_one_position_is_not_a_conflict()
    {
        Assert.False(SeriesTags.HasConflicts(new[] { "favourite", "Series: Test Saga", "Series Position: 3" }));
    }

    [Fact]
    public void Two_different_series_names_are_a_conflict()
    {
        Assert.True(SeriesTags.HasConflicts(new[] { "Series: Old Saga", "Series: Test Saga" }));
    }

    [Fact]
    public void The_same_series_name_in_another_case_is_not_a_conflict()
    {
        Assert.False(SeriesTags.HasConflicts(new[] { "Series: Test Saga", "Series: test saga" }));
    }

    [Fact]
    public void Two_different_positions_are_a_conflict()
    {
        Assert.True(SeriesTags.HasConflicts(new[] { "Series: Test Saga", "Series Position: 3", "Series Position: 3.5" }));
    }

    [Fact]
    public void The_same_position_twice_is_not_a_conflict()
    {
        Assert.False(SeriesTags.HasConflicts(new[] { "Series Position: 3", "Series Position: 3.0" }));
    }

    [Fact]
    public void A_position_tag_that_is_not_a_clean_number_is_a_conflict()
    {
        Assert.True(SeriesTags.HasConflicts(new[] { "Series: Test Saga", "Series Position: abc" }));
    }

    [Fact]
    public void A_book_with_no_plugin_tags_has_no_conflict()
    {
        Assert.False(SeriesTags.HasConflicts(new[] { "favourite" }));
        Assert.False(SeriesTags.HasConflicts(Array.Empty<string>()));
    }

    [Fact]
    public void A_series_name_with_a_trailing_colon_or_odd_spacing_is_kept_as_given()
    {
        Assert.Equal("Series: Part 1: Origins", SeriesTags.Build(new SeriesRef("Part 1: Origins", null))[0]);
    }
}
