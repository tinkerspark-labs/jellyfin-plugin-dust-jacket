using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesTextParserTests
{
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
