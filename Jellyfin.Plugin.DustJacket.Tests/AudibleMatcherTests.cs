using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AudibleMatcherTests
{
    private static AudibleCandidate Candidate(
        string asin = "B0TESTAAAA",
        string title = "Searchable Tale",
        string? subtitle = null,
        string[]? authors = null,
        string[]? narrators = null,
        int? minutes = 600) => new(asin, title, subtitle, authors ?? new[] { "Search Author" }, narrators ?? new[] { "Reader One" }, minutes);

    private static MatchQuery Query(string title = "Searchable Tale", string[]? authors = null, string[]? narrators = null, int? minutes = null)
        => new(title, authors ?? new[] { "Search Author" }, narrators ?? Array.Empty<string>(), minutes);

    private static string? Match(MatchQuery query, params AudibleCandidate[] candidates)
        => AudibleMatcher.Match(query, new AudibleSearchResult(candidates, candidates.Length));

    [Fact]
    public void One_book_with_the_same_title_and_author_is_a_match()
    {
        Assert.Equal("B0TESTAAAA", Match(Query(), Candidate()));
    }

    [Fact]
    public void A_different_title_is_not_a_match()
    {
        Assert.Null(Match(Query(), Candidate(title: "Searchable Tales")));
    }

    [Theory]
    [InlineData("searchable TALE")]
    [InlineData("Searchable Tale (Unabridged)")]
    [InlineData("Searchable Tale [B0TESTZZZZ]")]
    [InlineData("Searchable Tale, Book 2")]
    [InlineData("  Searchable:  Tale!  ")]
    public void Case_punctuation_brackets_unabridged_and_book_numbers_do_not_matter(string title)
    {
        Assert.Equal("B0TESTAAAA", Match(Query(title), Candidate()));
    }

    [Fact]
    public void A_different_book_number_is_not_a_match_but_the_same_number_is()
    {
        Assert.Null(Match(Query("Searchable Tale, Book 2"), Candidate(title: "Searchable Tale, Book 3")));
        Assert.Equal("B0TESTAAAA", Match(Query("Searchable Tale, Book 2"), Candidate(title: "Searchable Tale, Book 2")));
    }

    [Fact]
    public void WhyNot_names_the_reason_without_naming_the_book()
    {
        var none = new AudibleSearchResult(Array.Empty<AudibleCandidate>(), 0);
        Assert.Equal("the store found no book", AudibleMatcher.WhyNot(Query(), none));
        Assert.Equal("no title or no author to search with", AudibleMatcher.WhyNot(Query(authors: Array.Empty<string>()), none));
        var other = new AudibleSearchResult(new[] { Candidate(authors: new[] { "Someone Else" }) }, 1);
        Assert.Equal("the author does not match", AudibleMatcher.WhyNot(Query(), other));
    }

    [Fact]
    public void A_title_that_includes_the_subtitle_matches()
    {
        Assert.Equal("B0TESTAAAA", Match(Query("Searchable Tale: A Test Novel"), Candidate(subtitle: "A Test Novel")));
    }

    [Theory]
    [InlineData("T.A. Writer", "T. A. Writer")]
    [InlineData("ta writer", "T. A. Writer")]
    public void Initials_written_differently_still_match(string mine, string theirs)
    {
        Assert.Equal("B0TESTAAAA", Match(Query(authors: new[] { mine }), Candidate(authors: new[] { theirs })));
    }

    [Fact]
    public void A_translator_entry_does_not_count_against_the_author()
    {
        Assert.Equal("B0TESTAAAA", Match(Query(), Candidate(authors: new[] { "Search Author", "Someone - translator" })));
    }

    [Fact]
    public void Without_an_author_nothing_is_matched()
    {
        Assert.Null(Match(Query(authors: Array.Empty<string>()), Candidate()));
        Assert.Null(Match(Query(authors: new[] { "  " }), Candidate()));
    }

    [Fact]
    public void Another_author_is_not_a_match()
    {
        Assert.Null(Match(Query(authors: new[] { "Different Person" }), Candidate()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("[B0TESTAAAA]")]
    public void Without_a_title_nothing_is_matched(string title)
    {
        Assert.Null(Match(Query(title), Candidate()));
    }

    [Fact]
    public void Two_editions_that_cannot_be_told_apart_are_not_guessed()
    {
        Assert.Null(Match(Query(), Candidate("B0TESTAAAA"), Candidate("B0TESTBBBB")));
    }

    [Fact]
    public void The_running_time_picks_the_edition()
    {
        Assert.Equal("B0TESTBBBB", Match(Query(minutes: 626), Candidate("B0TESTAAAA", minutes: 664), Candidate("B0TESTBBBB", minutes: 625)));
    }

    [Fact]
    public void A_running_time_that_fits_nothing_gives_no_match_even_for_a_single_book()
    {
        Assert.Null(Match(Query(minutes: 100), Candidate(minutes: 600)));
    }

    [Theory]
    [InlineData(600, 605, true)]
    [InlineData(600, 612, true)]
    [InlineData(600, 613, false)]
    [InlineData(100, 105, true)]
    [InlineData(100, 106, false)]
    public void The_running_time_may_differ_by_two_percent_or_five_minutes(int theirs, int mine, bool matches)
    {
        Assert.Equal(matches ? "B0TESTAAAA" : null, Match(Query(minutes: mine), Candidate(minutes: theirs)));
    }

    [Fact]
    public void A_candidate_without_a_running_time_cannot_pass_a_running_time_check()
    {
        Assert.Null(Match(Query(minutes: 600), Candidate(minutes: null)));
    }

    [Fact]
    public void A_known_narrator_picks_the_edition()
    {
        var result = Match(
            Query(narrators: new[] { "reader two" }),
            Candidate("B0TESTAAAA", narrators: new[] { "Reader One" }),
            Candidate("B0TESTBBBB", narrators: new[] { "Reader Two" }));

        Assert.Equal("B0TESTBBBB", result);
    }

    [Fact]
    public void A_known_narrator_that_nobody_has_gives_no_match()
    {
        Assert.Null(Match(Query(narrators: new[] { "Someone Else" }), Candidate()));
    }

    [Fact]
    public void If_the_service_holds_more_results_than_it_showed_nothing_is_matched()
    {
        Assert.Null(AudibleMatcher.Match(Query(), new AudibleSearchResult(new[] { Candidate() }, 60)));
    }

    [Fact]
    public void The_same_book_listed_twice_is_still_one_match()
    {
        Assert.Equal("B0TESTAAAA", Match(Query(), Candidate(), Candidate()));
    }

    [Fact]
    public void An_edition_with_an_all_digit_asin_can_be_matched()
    {
        Assert.Equal("1000000001", Match(Query(), Candidate("1000000001")));
    }

    [Fact]
    public void An_id_in_no_known_form_is_not_matched()
    {
        Assert.Null(Match(Query(), Candidate("SKU-123")));
    }
}
