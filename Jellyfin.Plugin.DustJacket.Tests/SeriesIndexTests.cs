using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesIndexTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(12, 12)]
    [InlineData(0, 0)]
    public void A_whole_position_is_the_index_number(double position, int expected)
    {
        Assert.Equal(expected, SeriesIndex.ToIndexNumber((decimal)position));
    }

    [Theory]
    [InlineData(3.5, 3)]
    [InlineData(0.5, 0)]
    [InlineData(10.9, 10)]
    public void A_fractional_position_uses_its_whole_part_so_it_sits_next_to_its_neighbours(double position, int expected)
    {
        Assert.Equal(expected, SeriesIndex.ToIndexNumber((decimal)position));
    }

    [Fact]
    public void No_position_gives_no_index_number()
    {
        Assert.Null(SeriesIndex.ToIndexNumber(null));
    }

    [Fact]
    public void A_position_too_large_for_an_index_number_gives_none()
    {
        Assert.Null(SeriesIndex.ToIndexNumber(99999999999m));
    }
}
