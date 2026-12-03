using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class CreditRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static BookSnapshot Snapshot(
        string? asin = null, int? number = null, string[]? tags = null, string[]? narrators = null, string? overview = null,
        int? year = null, string[]? genres = null, string[]? studios = null, float? rating = null, string? cover = null)
        => BookSnapshot.Of(
            asin, number, tags ?? Array.Empty<string>(), narrators ?? Array.Empty<string>(), overview, year,
            genres ?? Array.Empty<string>(), studios ?? Array.Empty<string>(), rating, cover);

    private static Dictionary<BookDetail, DataSource> From(DataSource source, params BookDetail[] details)
        => details.ToDictionary(detail => detail, _ => source);

    [Fact]
    public void Blank_and_empty_values_are_missing()
    {
        var snapshot = Snapshot(asin: " ", overview: "  ", narrators: new[] { "" }, genres: Array.Empty<string>(), studios: new[] { " " }, cover: "");

        Assert.Empty(snapshot.Prints);
    }

    [Fact]
    public void Every_detail_with_a_value_has_a_print()
    {
        var snapshot = Snapshot(
            "B0TESTAAAA", 2, new[] { "Series: Saga" }, new[] { "N" }, "Text", 2000, new[] { "G" }, new[] { "P" }, 9f, "c1");

        Assert.Equal(Enum.GetValues<BookDetail>().OrderBy(d => d), snapshot.Prints.Keys.OrderBy(d => d));
    }

    [Fact]
    public void A_number_without_a_series_name_is_not_a_series()
    {
        Assert.False(Snapshot(number: 7, tags: new[] { "Favourite" }).Prints.ContainsKey(BookDetail.Series));
    }

    [Fact]
    public void Lists_ignore_order_and_letter_case_and_text_ignores_spacing()
    {
        var one = Snapshot(narrators: new[] { "Ann Example", "Bo Sample" }, genres: new[] { "Mystery", "Drama" }, overview: "A  tale.\r\nMore.");
        var other = Snapshot(narrators: new[] { "bo sample", " ANN EXAMPLE " }, genres: new[] { "drama", "mystery" }, overview: " A tale.\nMore. ");

        Assert.Equal(one.Prints, other.Prints);
    }

    [Fact]
    public void The_users_own_tags_do_not_change_the_series_print()
    {
        var one = Snapshot(number: 1, tags: new[] { "Series: Saga", "Series Position: 1" });
        var other = Snapshot(number: 1, tags: new[] { "Mine", "Series Position: 1", "Series: Saga" });

        Assert.Equal(one.Prints[BookDetail.Series], other.Prints[BookDetail.Series]);
    }

    [Fact]
    public void A_changed_series_number_changes_the_series_print()
    {
        var one = Snapshot(number: 1, tags: new[] { "Series: Saga" });
        var other = Snapshot(number: 2, tags: new[] { "Series: Saga" });

        Assert.NotEqual(one.Prints[BookDetail.Series], other.Prints[BookDetail.Series]);
    }

    [Fact]
    public void A_value_that_was_empty_is_added()
    {
        var after = Snapshot(overview: "Text");

        var credits = CreditRules.Evaluate(Snapshot(), after, From(DataSource.Audnexus, BookDetail.Summary), Now);

        var credit = Assert.Single(credits);
        Assert.Equal(BookDetail.Summary, credit.Key);
        Assert.Equal(new Credit(DataSource.Audnexus, CreditKind.Added, after.Prints[BookDetail.Summary], Now), credit.Value);
    }

    [Fact]
    public void A_value_that_differs_is_updated()
    {
        var credits = CreditRules.Evaluate(Snapshot(year: 1999), Snapshot(year: 2000), From(DataSource.Audible, BookDetail.Year), Now);

        Assert.Equal(CreditKind.Updated, credits[BookDetail.Year].Kind);
        Assert.Equal(DataSource.Audible, credits[BookDetail.Year].Source);
    }

    [Fact]
    public void An_unchanged_value_a_missing_value_and_a_value_of_unknown_origin_are_not_credited()
    {
        var before = Snapshot(year: 2000, overview: "Old");
        var after = Snapshot(year: 2000, genres: new[] { "G" });

        var credits = CreditRules.Evaluate(before, after, From(DataSource.Audnexus, BookDetail.Year, BookDetail.Summary), Now);

        Assert.Empty(credits);
    }
}
