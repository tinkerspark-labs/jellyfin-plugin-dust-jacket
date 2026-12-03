namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The order of the books in a series collection: by exact position, books with no position last, then by title.</summary>
public static class SeriesOrder
{
    public static List<T> Sort<T>(IEnumerable<T> books, Func<T, decimal?> position, Func<T, string> title)
        => books
            .OrderBy(book => position(book) is null)
            .ThenBy(book => position(book) ?? 0m)
            .ThenBy(title, StringComparer.OrdinalIgnoreCase)
            .ToList();
}
