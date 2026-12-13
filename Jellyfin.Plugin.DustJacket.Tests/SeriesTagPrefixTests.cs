using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesTagPrefixTests
{
    [Theory]
    [InlineData("Series:Old Saga")]
    [InlineData("Series Position:3")]
    [InlineData("Series Position End:4")]
    public void A_tag_without_the_space_is_the_users_and_is_neither_read_nor_a_conflict(string own)
    {
        var tags = SeriesTags.Replace(new[] { own }, new SeriesRef("New Saga", 1m, 2m));

        Assert.Contains(own, tags);
        Assert.False(SeriesTags.HasConflicts(tags));
        Assert.Equal(1m, SeriesTags.ReadPosition(tags));
        Assert.Equal(2m, SeriesTags.ReadPositionEnd(tags));
    }

    [Theory]
    [InlineData("series", true)]
    [InlineData("Year", false)]
    public void A_field_name_is_found_in_the_protected_list_whatever_its_case(string listed, bool expected)
        => Assert.Equal(expected, ProtectedFields.Includes(new[] { listed }, ProtectedFields.Series));
}
