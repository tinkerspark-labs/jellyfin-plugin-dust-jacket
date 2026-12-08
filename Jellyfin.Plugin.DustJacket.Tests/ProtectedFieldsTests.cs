using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class ProtectedFieldsTests
{
    private static readonly MappedMetadata Answer = new(
        "B0TESTAAAA", 4, "Test Saga", 4m, SeriesTags.Build(new SeriesRef("Test Saga", 4m)), "New text", 2001,
        new[] { "Fantasy" },
        new[] { new PersonRef("New Author", PersonRole.Author), new PersonRef("New Narrator", PersonRole.Narrator) },
        "https://example.invalid/cover.jpg", new[] { "New Publisher" }, 9.0f);

    private static readonly ExistingValues Existing = new(
        2, 1999, null, Array.Empty<string>(), new[] { "mine" },
        new[] { new PersonRef("My Author", PersonRole.Author) }, Array.Empty<string>(), null);

    [Fact]
    public void Nothing_protected_changes_nothing()
        => Assert.Equal(Answer, ProtectedFields.Apply(Answer, Existing, Array.Empty<string>()));

    [Fact]
    public void A_protected_field_keeps_the_book_value_even_when_it_is_empty()
    {
        var result = ProtectedFields.Apply(Answer, Existing, new[] { "Description", "year", "Genres", "Publisher", "Rating" });

        Assert.Null(result.Overview);
        Assert.Equal(1999, result.ProductionYear);
        Assert.Empty(result.Genres);
        Assert.Empty(result.Studios);
        Assert.Null(result.CommunityRating);
    }

    [Fact]
    public void Authors_and_narrators_are_protected_one_by_one()
    {
        var result = ProtectedFields.Apply(Answer, Existing, new[] { "Authors" });

        Assert.Equal(new[] { new PersonRef("My Author", PersonRole.Author), new PersonRef("New Narrator", PersonRole.Narrator) }, result.People);
    }

    [Fact]
    public void Protecting_the_series_keeps_number_and_tags_and_writes_no_series()
    {
        var result = ProtectedFields.Apply(Answer, Existing, new[] { "Series" });

        Assert.Equal(2, result.IndexNumber);
        Assert.Equal(new[] { "mine" }, result.Tags);
        Assert.Null(result.SeriesName);
        Assert.Null(result.SeriesPosition);
        Assert.Equal("New text", result.Overview);
    }

    [Fact]
    public void An_unknown_name_is_ignored()
    {
        var result = ProtectedFields.Apply(Answer, Existing, new[] { "Nonsense" });

        Assert.Equal(Answer.People, result.People);
        Assert.Equal(Answer.Overview, result.Overview);
        Assert.Equal(Answer.IndexNumber, result.IndexNumber);
    }
}
