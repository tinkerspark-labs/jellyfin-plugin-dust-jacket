namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Merges two sources' answers about one book: the preferred one wins field by field, the other fills the gaps.</summary>
public static class BookCombiner
{
    public static SourceBook Combine(SourceBook preferred, SourceBook? other)
    {
        if (other is null)
        {
            return preferred;
        }

        return new SourceBook(
            preferred.Asin ?? other.Asin,
            Text(preferred.Title, other.Title),
            List(preferred.Authors, other.Authors),
            List(preferred.Narrators, other.Narrators),
            Text(preferred.Description, other.Description),
            preferred.ReleaseYear ?? other.ReleaseYear,
            Text(preferred.Isbn, other.Isbn),
            Text(preferred.Language, other.Language),
            Text(preferred.ImageUrl, other.ImageUrl),
            List(preferred.Genres, other.Genres),
            Series(preferred.SeriesPrimary, other.SeriesPrimary),
            preferred.SeriesSecondary ?? other.SeriesSecondary,
            Text(preferred.Publisher, other.Publisher),
            preferred.Rating ?? other.Rating)
        {
            Origins = Origins(preferred.Origins, other.Origins),
        };
    }

    private static Dictionary<BookDetail, DataSource> Origins(
        IReadOnlyDictionary<BookDetail, DataSource> preferred, IReadOnlyDictionary<BookDetail, DataSource> other)
    {
        var merged = new Dictionary<BookDetail, DataSource>(other);
        foreach (var (detail, source) in preferred)
        {
            merged[detail] = source;
        }

        return merged;
    }

    private static string? Text(string? preferred, string? other) => string.IsNullOrWhiteSpace(preferred) ? other : preferred;

    private static IReadOnlyList<string> List(IReadOnlyList<string> preferred, IReadOnlyList<string> other) => preferred.Count > 0 ? preferred : other;

    /// <summary>A preferred series with no number takes the number only from the same series.</summary>
    private static SourceSeries? Series(SourceSeries? preferred, SourceSeries? other)
    {
        if (preferred is null)
        {
            return other;
        }

        return preferred.Position is null && other is not null && string.Equals(preferred.Name.Trim(), other.Name.Trim(), StringComparison.OrdinalIgnoreCase)
            ? preferred with { Position = other.Position, PositionEnd = other.PositionEnd }
            : preferred;
    }
}
