namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// What the statistics page shows. <paramref name="Filled"/> is the number of books holding at least one value Dust Jacket supplied.
/// A book is complete when it has a narrator, a summary, a cover and an Audible id and, only if it is in a series, its number.
/// </summary>
public sealed record StatisticsReport(
    int Total,
    int Complete,
    int Incomplete,
    int Filled,
    int NotInSeries,
    IReadOnlyList<BookRef> IncompleteBooks,
    IReadOnlyList<SourceRow> Sources,
    IReadOnlyList<DetailRow> Details);
