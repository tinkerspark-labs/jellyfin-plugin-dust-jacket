namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>One audiobook as the library holds it now.</summary>
public sealed record LibraryBook(Guid Id, string Name, BookSnapshot Values, bool InSeries, bool HasSeriesNumber)
{
    /// <summary>
    /// A book is in a series when it carries a series tag or a series name. Its number is the exact position tag, else the book's
    /// whole number.
    /// </summary>
    public static LibraryBook Of(Guid id, string name, BookSnapshot values, IReadOnlyList<string> tags, string? seriesName, int? indexNumber)
    {
        var inSeries = !string.IsNullOrWhiteSpace(seriesName)
            || tags.Any(tag => tag.TrimStart().StartsWith(SeriesTags.NamePrefix, StringComparison.Ordinal));
        return new LibraryBook(id, name, values, inSeries, indexNumber is not null || SeriesTags.ReadPosition(tags) is not null);
    }
}
