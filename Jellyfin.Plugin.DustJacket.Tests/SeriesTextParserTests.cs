using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesTextParserTests
{
    [Theory]
    [InlineData("Test Saga #3", "Test Saga", 3)]
    [InlineData("  Test   Saga  #3  ", "Test Saga", 3)]
    [InlineData("Test Saga #3.5", "Test Saga", 3.5)]
    [InlineData("Test Saga #0", "Test Saga", 0)]
    public void A_name_with_a_hash_number_is_split(string text, string name, double position)
    {
        var series = SeriesTextParser.Parse(text);
        Assert.NotNull(series);
        Assert.Equal(name, series!.Name);
        Assert.Equal((decimal)position, series.Position);
    }

    [Theory]
    [InlineData("Test Saga")]
    [InlineData("  Test Saga ")]
    public void A_name_without_a_number_has_no_position(string text)
    {
        var series = SeriesTextParser.Parse(text);
        Assert.NotNull(series);
        Assert.Equal("Test Saga", series!.Name);
        Assert.Null(series.Position);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("#3")]
    public void Text_without_a_series_name_gives_nothing(string? text)
    {
        Assert.Null(SeriesTextParser.Parse(text));
    }

    [Fact]
    public void A_hash_inside_the_name_that_is_not_a_trailing_number_is_kept()
    {
        var series = SeriesTextParser.Parse("Agent #7 Files");
        Assert.NotNull(series);
        Assert.Equal("Agent #7 Files", series!.Name);
        Assert.Null(series.Position);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData(" 12 ", 12)]
    [InlineData("1.5", 1.5)]
    public void A_plain_position_is_parsed(string text, double expected)
    {
        Assert.Equal((decimal)expected, SeriesTextParser.ParsePosition(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1-3")]
    [InlineData("Book One")]
    [InlineData("-2")]
    public void A_position_that_is_not_one_plain_number_is_not_guessed(string? text)
    {
        Assert.Null(SeriesTextParser.ParsePosition(text));
    }
}
