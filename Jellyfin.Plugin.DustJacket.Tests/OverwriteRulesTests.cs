using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class OverwriteRulesTests
{
    private static MappedMetadata Incoming(
        int? index = 4,
        decimal? position = 4m,
        string? overview = "Incoming overview",
        int? year = 2001,
        string[]? genres = null,
        PersonRef[]? people = null,
        string? seriesName = "Test Saga",
        string[]? studios = null,
        float? rating = 9.0f)
    {
        var series = seriesName is null ? null : new SeriesRef(seriesName, position);
        return new MappedMetadata(
            "B0TESTAAAA",
            index,
            seriesName,
            position,
            SeriesTags.Build(series),
            overview,
            year,
            genres ?? new[] { "Fantasy" },
            people ?? new[] { new PersonRef("Incoming Author", PersonRole.Author), new PersonRef("Incoming Narrator", PersonRole.Narrator) },
            studios ?? new[] { "Incoming Publisher" },
            rating);
    }

    private static ExistingValues Existing(
        int? index = null,
        int? year = null,
        string? overview = null,
        string[]? genres = null,
        string[]? tags = null,
        PersonRef[]? people = null,
        string[]? studios = null,
        float? rating = null) => new(
            index, year, overview, genres ?? Array.Empty<string>(), tags ?? Array.Empty<string>(), people ?? Array.Empty<PersonRef>(),
            studios ?? Array.Empty<string>(), rating);

    [Fact]
    public void Existing_text_and_year_are_kept_when_only_empty_fields_may_be_filled()
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(year: 1999, overview: "User overview"), OverwritePolicy.FillEmptyOnly);

        Assert.Equal("User overview", result.Overview);
        Assert.Equal(1999, result.ProductionYear);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_existing_overview_is_filled(string? existing)
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(overview: existing), OverwritePolicy.FillEmptyOnly);

        Assert.Equal("Incoming overview", result.Overview);
    }

    [Fact]
    public void A_missing_year_is_filled()
    {
        Assert.Equal(2001, OverwriteRules.Apply(Incoming(), Existing(), OverwritePolicy.FillEmptyOnly).ProductionYear);
    }

    [Fact]
    public void Genres_are_added_to_the_existing_ones_without_duplicates()
    {
        var result = OverwriteRules.Apply(Incoming(genres: new[] { "Fantasy", "Adventure" }), Existing(genres: new[] { "Audiobook", "fantasy" }), OverwritePolicy.FillEmptyOnly);

        Assert.Equal(new[] { "Audiobook", "fantasy", "Adventure" }, result.Genres);
    }

    [Fact]
    public void Existing_authors_are_kept_and_missing_narrators_are_filled()
    {
        var existing = Existing(people: new[] { new PersonRef("Existing Author", PersonRole.Author) });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(
            new[] { new PersonRef("Existing Author", PersonRole.Author), new PersonRef("Incoming Narrator", PersonRole.Narrator) },
            result.People);
    }

    [Fact]
    public void Existing_narrators_are_kept_and_missing_authors_are_filled()
    {
        var existing = Existing(people: new[] { new PersonRef("Existing Narrator", PersonRole.Narrator) });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(
            new[] { new PersonRef("Incoming Author", PersonRole.Author), new PersonRef("Existing Narrator", PersonRole.Narrator) },
            result.People);
    }

    [Fact]
    public void A_book_with_no_series_data_yet_gets_the_incoming_series_and_keeps_the_users_tags()
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(tags: new[] { "favourite" }), OverwritePolicy.FillEmptyOnly);

        Assert.Equal(4, result.IndexNumber);
        Assert.Equal(new[] { "favourite", "Series: Test Saga", "Series Position: 4" }, result.Tags);
    }

    [Fact]
    public void A_book_whose_series_was_written_by_the_plugin_is_updated()
    {
        var existing = Existing(index: 3, tags: new[] { "favourite", "Series: Test Saga", "Series Position: 3" });

        var result = OverwriteRules.Apply(Incoming(index: 4, position: 4m), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(4, result.IndexNumber);
        Assert.Equal(new[] { "favourite", "Series: Test Saga", "Series Position: 4" }, result.Tags);
    }

    [Fact]
    public void A_half_book_written_by_the_plugin_is_recognised_as_its_own()
    {
        var existing = Existing(index: 3, tags: new[] { "Series: Test Saga", "Series Position: 3.5" });

        var result = OverwriteRules.Apply(Incoming(index: 4, position: 4m), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(4, result.IndexNumber);
    }

    [Fact]
    public void A_number_the_user_set_with_no_plugin_tags_is_left_alone_and_no_series_tags_are_added()
    {
        var existing = Existing(index: 7, tags: new[] { "favourite" });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(7, result.IndexNumber);
        Assert.Equal(new[] { "favourite" }, result.Tags);
        Assert.Null(result.SeriesPosition);
    }

    [Fact]
    public void With_the_setting_on_a_bare_number_is_a_track_number_and_the_source_replaces_it()
    {
        var existing = Existing(index: 1, tags: new[] { "favourite" });

        var result = OverwriteRules.Apply(Incoming(index: 4, position: 4m), existing, OverwritePolicy.FillEmptyOnly, bareNumberIsTrack: true);

        Assert.Equal(4, result.IndexNumber);
        Assert.Equal(new[] { "favourite", "Series: Test Saga", "Series Position: 4" }, result.Tags);
    }

    [Fact]
    public void With_the_setting_on_a_number_stays_when_the_source_has_no_number_for_the_book()
    {
        var existing = Existing(index: 7, tags: new[] { "favourite" });

        var result = OverwriteRules.Apply(Incoming(index: null, position: null), existing, OverwritePolicy.FillEmptyOnly, bareNumberIsTrack: true);

        Assert.Equal(7, result.IndexNumber);
    }

    [Fact]
    public void With_the_setting_on_a_number_the_user_changed_after_the_plugin_wrote_it_is_still_left_alone()
    {
        var existing = Existing(index: 7, tags: new[] { "Series: Test Saga", "Series Position: 3" });

        var result = OverwriteRules.Apply(Incoming(index: 4, position: 4m), existing, OverwritePolicy.FillEmptyOnly, bareNumberIsTrack: true);

        Assert.Equal(7, result.IndexNumber);
    }

    [Fact]
    public void A_number_the_user_changed_after_the_plugin_wrote_it_is_left_alone()
    {
        var existing = Existing(index: 7, tags: new[] { "Series: Test Saga", "Series Position: 3" });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(7, result.IndexNumber);
        Assert.Equal(new[] { "Series: Test Saga", "Series Position: 3" }, result.Tags);
    }

    [Fact]
    public void A_book_that_turns_out_to_have_no_series_loses_the_plugins_old_series_data_only()
    {
        var existing = Existing(index: 3, tags: new[] { "favourite", "Series: Test Saga", "Series Position: 3" });

        var result = OverwriteRules.Apply(Incoming(index: null, position: null, seriesName: null), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Null(result.IndexNumber);
        Assert.Equal(new[] { "favourite" }, result.Tags);
    }

    [Fact]
    public void Replace_takes_the_incoming_values_but_never_blanks_a_field_out()
    {
        var existing = Existing(index: 7, year: 1999, overview: "User overview", tags: new[] { "favourite" });

        var result = OverwriteRules.Apply(Incoming(overview: null), existing, OverwritePolicy.Replace);

        Assert.Equal(4, result.IndexNumber);
        Assert.Equal(2001, result.ProductionYear);
        Assert.Equal("User overview", result.Overview);
        Assert.Equal(new[] { "favourite", "Series: Test Saga", "Series Position: 4" }, result.Tags);
    }

    [Fact]
    public void Replace_uses_the_incoming_people_and_genres_when_there_are_any()
    {
        var existing = Existing(genres: new[] { "Audiobook" }, people: new[] { new PersonRef("Existing Author", PersonRole.Author) });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.Replace);

        Assert.Equal(new[] { "Fantasy" }, result.Genres);
        Assert.Equal(new[] { new PersonRef("Incoming Author", PersonRole.Author), new PersonRef("Incoming Narrator", PersonRole.Narrator) }, result.People);
    }

    [Fact]
    public void Replace_keeps_existing_people_when_the_source_has_none()
    {
        var existing = Existing(people: new[] { new PersonRef("Existing Author", PersonRole.Author) });

        var result = OverwriteRules.Apply(Incoming(people: Array.Empty<PersonRef>()), existing, OverwritePolicy.Replace);

        Assert.Equal(new[] { new PersonRef("Existing Author", PersonRole.Author) }, result.People);
    }

    [Fact]
    public void An_existing_rating_and_studio_are_kept_when_only_empty_fields_may_be_filled()
    {
        var existing = Existing(rating: 6.0f, studios: new[] { "Existing Studio" });

        var result = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.FillEmptyOnly);

        Assert.Equal(6.0f, result.CommunityRating);
        Assert.Equal(new[] { "Existing Studio" }, result.Studios);
    }

    [Fact]
    public void Blank_existing_studios_count_as_empty()
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(studios: new[] { "", "   " }), OverwritePolicy.FillEmptyOnly);

        Assert.Equal(new[] { "Incoming Publisher" }, result.Studios);
    }

    [Fact]
    public void A_missing_rating_and_studio_are_filled()
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(), OverwritePolicy.FillEmptyOnly);

        Assert.Equal(9.0f, result.CommunityRating);
        Assert.Equal(new[] { "Incoming Publisher" }, result.Studios);
    }

    [Fact]
    public void Replace_takes_the_source_rating_and_studio_but_never_blanks_them_out()
    {
        var existing = Existing(rating: 6.0f, studios: new[] { "Existing Studio" });

        var replaced = OverwriteRules.Apply(Incoming(), existing, OverwritePolicy.Replace);
        var kept = OverwriteRules.Apply(Incoming(rating: null, studios: Array.Empty<string>()), existing, OverwritePolicy.Replace);

        Assert.Equal(9.0f, replaced.CommunityRating);
        Assert.Equal(new[] { "Incoming Publisher" }, replaced.Studios);
        Assert.Equal(6.0f, kept.CommunityRating);
        Assert.Equal(new[] { "Existing Studio" }, kept.Studios);
    }

    [Fact]
    public void The_asin_always_comes_from_the_source()
    {
        var result = OverwriteRules.Apply(Incoming(), Existing(overview: "x"), OverwritePolicy.FillEmptyOnly);

        Assert.Equal("B0TESTAAAA", result.Asin);
    }
}
