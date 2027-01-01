using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class StatisticsCalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly BookDetail[] Needed = { BookDetail.Narrator, BookDetail.Summary, BookDetail.Cover, BookDetail.AudibleId };

    private static Dictionary<Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>> NoCredits => new();

    private static LibraryBook Book(string name, BookDetail[]? has = null, bool inSeries = false, bool numbered = false)
        => new(
            Guid.NewGuid(), name,
            new BookSnapshot((has ?? Needed).ToDictionary(detail => detail, detail => "now-" + detail)),
            inSeries, numbered);

    private static (Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>) Credited(
        LibraryBook book, params (BookDetail Detail, DataSource Source, CreditKind Kind, string Print)[] credits)
        => (book.Id, credits.GroupBy(c => c.Detail).ToDictionary(
            group => group.Key,
            group => (IReadOnlyList<Credit>)group.Select(c => new Credit(c.Source, c.Kind, c.Print, Now)).ToList()));

    private static Dictionary<Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>> Record(
        params (Guid Book, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>> Details)[] books)
        => books.ToDictionary(b => b.Book, b => b.Details);

    [Fact]
    public void A_standalone_book_with_narrator_summary_cover_and_audible_id_is_complete()
    {
        var report = StatisticsCalculator.Calculate(new[] { Book("A") }, NoCredits);

        Assert.Equal((1, 1, 0, 1), (report.Total, report.Complete, report.Incomplete, report.NotInSeries));
        Assert.Empty(report.IncompleteBooks);
    }

    [Theory]
    [InlineData(BookDetail.Narrator)]
    [InlineData(BookDetail.Summary)]
    [InlineData(BookDetail.Cover)]
    [InlineData(BookDetail.AudibleId)]
    public void A_book_without_one_of_the_needed_details_is_incomplete(BookDetail missing)
    {
        var book = Book("A", Needed.Where(detail => detail != missing).ToArray());

        var report = StatisticsCalculator.Calculate(new[] { book }, NoCredits);

        Assert.Equal((0, 1), (report.Complete, report.Incomplete));
        Assert.Equal(new BookRef(book.Id, "A"), Assert.Single(report.IncompleteBooks));
        var row = report.Details.Single(d => d.Detail == missing);
        Assert.Equal((0, 1), (row.Have, row.Missing));
        Assert.Equal(book.Id, Assert.Single(row.MissingBooks).Id);
    }

    [Theory]
    [InlineData(BookDetail.Year)]
    [InlineData(BookDetail.Genres)]
    [InlineData(BookDetail.Publisher)]
    [InlineData(BookDetail.Rating)]
    public void The_other_details_do_not_make_a_book_incomplete_but_are_counted(BookDetail other)
    {
        var report = StatisticsCalculator.Calculate(new[] { Book("A") }, NoCredits);

        Assert.Equal(1, report.Complete);
        Assert.Equal(1, report.Details.Single(d => d.Detail == other).Missing);
    }

    [Fact]
    public void A_book_in_a_series_without_a_number_is_listed_but_still_complete()
    {
        var books = new[] { Book("Numbered", inSeries: true, numbered: true), Book("Not numbered", inSeries: true), Book("Alone") };

        var report = StatisticsCalculator.Calculate(books, NoCredits);

        Assert.Equal((3, 0, 1), (report.Complete, report.Incomplete, report.NotInSeries));
        var series = report.Details.Single(d => d.Detail == BookDetail.Series);
        Assert.Equal((2, 1), (series.Have, series.Missing));
        Assert.Equal("Not numbered", Assert.Single(series.MissingBooks).Name);
    }

    [Fact]
    public void A_credit_counts_only_while_the_book_holds_that_value()
    {
        var held = Book("Held");
        var edited = Book("Edited");
        var record = Record(
            Credited(held, (BookDetail.Summary, DataSource.Audnexus, CreditKind.Added, "now-Summary")),
            Credited(edited, (BookDetail.Summary, DataSource.Audnexus, CreditKind.Added, "what it was"),
                (BookDetail.Year, DataSource.Audnexus, CreditKind.Added, "gone")));

        var report = StatisticsCalculator.Calculate(new[] { held, edited }, record);

        Assert.Equal(1, report.Filled);
        var row = report.Details.Single(d => d.Detail == BookDetail.Summary);
        Assert.Equal((2, 1, 0), (row.Have, row.Added, row.Updated));
        Assert.Equal(0, report.Details.Single(d => d.Detail == BookDetail.Year).Added);
    }

    [Fact]
    public void An_earlier_value_still_counts_when_a_later_one_was_not_applied()
    {
        var book = Book("A");
        var record = Record(Credited(
            book,
            (BookDetail.Summary, DataSource.Audible, CreditKind.Updated, "never applied"),
            (BookDetail.Summary, DataSource.Audnexus, CreditKind.Added, "now-Summary")));

        var report = StatisticsCalculator.Calculate(new[] { book }, record);

        Assert.Equal(new SourceRow(DataSource.Audnexus, 1, 1), report.Sources.Single(s => s.Source == DataSource.Audnexus));
        Assert.Equal(new SourceRow(DataSource.Audible, 0, 0), report.Sources.Single(s => s.Source == DataSource.Audible));
    }

    [Fact]
    public void Books_and_details_are_counted_per_source_and_a_book_is_filled_once()
    {
        var one = Book("One");
        var two = Book("Two");
        var record = Record(
            Credited(one,
                (BookDetail.Summary, DataSource.Audnexus, CreditKind.Added, "now-Summary"),
                (BookDetail.Narrator, DataSource.Audnexus, CreditKind.Updated, "now-Narrator"),
                (BookDetail.Cover, DataSource.Audible, CreditKind.Added, "now-Cover")),
            Credited(two, (BookDetail.AudibleId, DataSource.AudibleSearch, CreditKind.Added, "now-AudibleId")),
            (Guid.NewGuid(), Credited(one, (BookDetail.Summary, DataSource.YourFiles, CreditKind.Added, "now-Summary")).Item2));

        var report = StatisticsCalculator.Calculate(new[] { one, two }, record);

        Assert.Equal(2, report.Filled);
        Assert.Equal(
            new[]
            {
                new SourceRow(DataSource.YourFiles, 0, 0),
                new SourceRow(DataSource.Audnexus, 1, 2),
                new SourceRow(DataSource.Audible, 1, 1),
                new SourceRow(DataSource.AudibleSearch, 1, 1),
            },
            report.Sources);
        var narrator = report.Details.Single(d => d.Detail == BookDetail.Narrator);
        Assert.Equal((0, 1), (narrator.Added, narrator.Updated));
    }

    [Fact]
    public void An_empty_library_gives_zeros()
    {
        var report = StatisticsCalculator.Calculate(Array.Empty<LibraryBook>(), NoCredits);

        Assert.Equal((0, 0, 0, 0, 0), (report.Total, report.Complete, report.Incomplete, report.Filled, report.NotInSeries));
        Assert.Empty(report.IncompleteBooks);
        Assert.Equal(4, report.Sources.Count);
        Assert.Equal(Enum.GetValues<BookDetail>(), report.Details.Select(d => d.Detail));
        Assert.All(report.Details, d => Assert.Empty(d.MissingBooks));
    }

    [Fact]
    public void Book_lists_are_in_name_order()
    {
        var books = new[] { Book("beta", Array.Empty<BookDetail>()), Book("Alpha", Array.Empty<BookDetail>()), Book("gamma", Array.Empty<BookDetail>()) };

        var report = StatisticsCalculator.Calculate(books, NoCredits);

        var names = new[] { "Alpha", "beta", "gamma" };
        Assert.Equal(names, report.IncompleteBooks.Select(b => b.Name));
        Assert.Equal(names, report.Details.Single(d => d.Detail == BookDetail.Summary).MissingBooks.Select(b => b.Name));
    }
}
