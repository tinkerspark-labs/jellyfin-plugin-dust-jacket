namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Counts the library against the record. A credit counts only while the book holds the very value it was given for.</summary>
public static class StatisticsCalculator
{
    private static readonly BookDetail[] Needed = { BookDetail.Narrator, BookDetail.Summary, BookDetail.Cover, BookDetail.AudibleId };

    public static StatisticsReport Calculate(
        IReadOnlyList<LibraryBook> books,
        IReadOnlyDictionary<Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>> credits)
    {
        var ordered = books.OrderBy(book => book.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var counted = ordered.SelectMany(book => Counted(book, credits)).ToList();
        var incomplete = ordered.Where(book => !IsComplete(book)).Select(Ref).ToList();

        var sources = Enum.GetValues<DataSource>()
            .Select(source =>
            {
                var mine = counted.Where(entry => entry.Credit.Source == source).ToList();
                return new SourceRow(source, mine.Select(entry => entry.Book).Distinct().Count(), mine.Count);
            })
            .ToList();

        var details = Enum.GetValues<BookDetail>()
            .Select(detail =>
            {
                var series = detail == BookDetail.Series;
                var have = ordered.Count(book => series ? book.InSeries : book.Values.Prints.ContainsKey(detail));
                var missing = ordered
                    .Where(book => series ? book.InSeries && !book.HasSeriesNumber : !book.Values.Prints.ContainsKey(detail))
                    .Select(Ref)
                    .ToList();
                var mine = counted.Where(entry => entry.Detail == detail).ToList();
                return new DetailRow(
                    detail,
                    have,
                    mine.Count(entry => entry.Credit.Kind == CreditKind.Added),
                    mine.Count(entry => entry.Credit.Kind == CreditKind.Updated),
                    missing.Count,
                    missing);
            })
            .ToList();

        return new StatisticsReport(
            ordered.Count,
            ordered.Count - incomplete.Count,
            incomplete.Count,
            counted.Select(entry => entry.Book).Distinct().Count(),
            ordered.Count(book => !book.InSeries),
            incomplete,
            sources,
            details);
    }

    // A missing book number does not make a book incomplete: many series (Star Wars, collections) have no position in any source.
    // The books without one are still listed per detail.
    private static bool IsComplete(LibraryBook book) => Needed.All(book.Values.Prints.ContainsKey);

    private static IEnumerable<(Guid Book, BookDetail Detail, Credit Credit)> Counted(
        LibraryBook book, IReadOnlyDictionary<Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>> credits)
    {
        if (!credits.TryGetValue(book.Id, out var details))
        {
            yield break;
        }

        foreach (var (detail, print) in book.Values.Prints)
        {
            if (details.TryGetValue(detail, out var values) && values.FirstOrDefault(value => value.Print == print) is { } credit)
            {
                yield return (book.Id, detail, credit);
            }
        }
    }

    private static BookRef Ref(LibraryBook book) => new(book.Id, book.Name);
}
