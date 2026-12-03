using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class LibraryReadingTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static ExistingValues Values(int? number = null, string[]? tags = null, PersonRef[]? people = null)
        => new(number, 2000, "Text", new[] { "G" }, tags ?? Array.Empty<string>(), people ?? Array.Empty<PersonRef>(), new[] { "P" }, 9f);

    [Fact]
    public void The_same_values_have_the_same_prints_on_the_book_and_in_an_answer()
    {
        var people = new[] { new PersonRef("Writer", PersonRole.Author), new PersonRef("Reader", PersonRole.Narrator) };
        var tags = new[] { "Series: Saga", "Series Position: 2" };
        var answer = new MappedMetadata("B0TESTAAAA", 2, "Saga", 2m, tags, "Text", 2000, new[] { "G" }, people, null, new[] { "P" }, 9f);

        var onBook = BookSnapshot.From("B0TESTAAAA", Values(2, tags, people), null);

        Assert.Equal(onBook.Prints, BookSnapshot.From(answer).Prints);
    }

    [Fact]
    public void Only_narrators_count_as_the_narrator_detail()
    {
        var snapshot = BookSnapshot.From(null, Values(people: new[] { new PersonRef("Writer", PersonRole.Author) }), "123");

        Assert.False(snapshot.Prints.ContainsKey(BookDetail.Narrator));
        Assert.True(snapshot.Prints.ContainsKey(BookDetail.Cover));
    }

    [Theory]
    [InlineData(new[] { "Series: Saga", "Series Position: 2.5" }, null, null, true, true)]
    [InlineData(new[] { "Series: Saga" }, null, null, true, false)]
    [InlineData(new[] { "Series: Saga" }, null, 3, true, true)]
    [InlineData(new string[0], "Saga", null, true, false)]
    [InlineData(new[] { "Mine" }, " ", 4, false, true)]
    [InlineData(new string[0], null, null, false, false)]
    public void A_book_is_in_a_series_by_its_series_tag_or_series_name(string[] tags, string? seriesName, int? number, bool inSeries, bool numbered)
    {
        var id = Guid.NewGuid();
        var snapshot = new BookSnapshot(new Dictionary<BookDetail, string>());

        var book = LibraryBook.Of(id, "Name", snapshot, tags, seriesName, number);

        Assert.Equal((id, "Name", inSeries, numbered), (book.Id, book.Name, book.InSeries, book.HasSeriesNumber));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(180, false)]
    [InlineData(181, true)]
    public void A_download_is_given_up_a_minute_after_the_time_a_cover_could_be_saved(int secondsAfter, bool expected)
    {
        var waiting = new Credit(DataSource.Audnexus, CreditKind.Added, string.Empty, At);

        Assert.Equal(expected, CoverCredit.IsTooLate(waiting, At.AddSeconds(secondsAfter)));
    }

    [Theory]
    [InlineData(-60, false)]
    [InlineData(-2, true)]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(180, false)]
    public void A_downloaded_cover_is_the_books_cover_only_if_it_was_saved_right_then(int secondsAfter, bool expected)
    {
        var waiting = new Credit(DataSource.Audnexus, CreditKind.Added, string.Empty, At);

        Assert.Equal(expected, CoverCredit.IsSaved(waiting, At.AddSeconds(secondsAfter).UtcDateTime));
    }
}
