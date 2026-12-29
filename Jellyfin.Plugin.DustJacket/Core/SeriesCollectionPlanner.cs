using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>A book that belongs to a series, as read from its tags.</summary>
public sealed record SeriesBook(string Id, string Title, string SeriesName, decimal? Position);

/// <summary>A collection the plugin created earlier, with its books in their current order.</summary>
public sealed record ManagedCollection(string Id, string SeriesName, IReadOnlyList<string> BookIds);

public sealed record CollectionCreate(string SeriesName, IReadOnlyList<string> BookIds);

/// <summary>The collection's books must be emptied and added again in this order.</summary>
public sealed record CollectionRebuild(string CollectionId, string SeriesName, IReadOnlyList<string> BookIds);

public sealed record CollectionPlan(
    IReadOnlyList<CollectionCreate> Creates,
    IReadOnlyList<CollectionRebuild> Rebuilds,
    IReadOnlyList<string> DeleteIds);

/// <summary>
/// Works out what to create, rebuild and delete so there is one collection per series with at least <c>minBooks</c> books, in exact series
/// order. Only collections the plugin created are passed in, so a collection the user made is never touched.
/// </summary>
public static class SeriesCollectionPlanner
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    public static CollectionPlan Plan(IEnumerable<SeriesBook> books, IEnumerable<ManagedCollection> existing, int minBooks = 2)
    {
        var wanted = books
            .Where(book => !string.IsNullOrWhiteSpace(book.SeriesName))
            .GroupBy(book => Key(book.SeriesName))
            .Select(group => (Key: group.Key, Name: DisplayName(group), Books: group.ToList()))
            // A book split into several files is several items with one number: it counts once.
            .Where(series => series.Books.Select(book => book.Position?.ToString() ?? book.Id).Distinct().Count() >= minBooks)
            .OrderBy(series => series.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                series => series.Key,
                series => (series.Name, Ids: (IReadOnlyList<string>)SeriesOrder.Sort(series.Books, b => b.Position, b => b.Title).Select(b => b.Id).ToList()));

        var creates = new List<CollectionCreate>();
        var rebuilds = new List<CollectionRebuild>();
        var deletes = new List<string>();
        var kept = new HashSet<string>();

        foreach (var collection in existing)
        {
            var key = Key(collection.SeriesName);
            if (!wanted.TryGetValue(key, out var target) || !kept.Add(key))
            {
                deletes.Add(collection.Id);
            }
            else if (!collection.BookIds.SequenceEqual(target.Ids))
            {
                rebuilds.Add(new CollectionRebuild(collection.Id, target.Name, target.Ids));
            }
        }

        foreach (var (key, target) in wanted)
        {
            if (!kept.Contains(key))
            {
                creates.Add(new CollectionCreate(target.Name, target.Ids));
            }
        }

        return new CollectionPlan(creates, rebuilds, deletes);
    }

    private static string Clean(string name) => Spaces.Replace(name.Trim(), " ");

    private static string Key(string name) => Clean(name).ToLowerInvariant();

    private static string DisplayName(IEnumerable<SeriesBook> group)
        => group.GroupBy(book => Clean(book.SeriesName))
            .OrderByDescending(spelling => spelling.Count())
            .ThenBy(spelling => spelling.Key, StringComparer.Ordinal)
            .First().Key;
}
