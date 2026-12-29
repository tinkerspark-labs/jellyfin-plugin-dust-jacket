namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>What the plugin may do with values a book already has.</summary>
public enum OverwritePolicy
{
    /// <summary>Keep every value that is already there and only fill what is empty (the default).</summary>
    FillEmptyOnly,

    /// <summary>The source's values win wherever it has one. A field is never blanked out because the source has nothing.</summary>
    Replace,
}

/// <summary>The values a book already has, read from the library before the provider answers.</summary>
public sealed record ExistingValues(
    int? IndexNumber,
    int? ProductionYear,
    string? Overview,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PersonRef> People,
    IReadOnlyList<string> Studios,
    float? CommunityRating);

/// <summary>
/// Decides what the provider returns for each field. Jellyfin keeps a value on "Replace all metadata" only if the provider
/// returns it, so with the default policy the provider hands existing values back. The series group (book number and series tags) counts as the
/// plugin's own if the book has no number yet, or if its number still matches the plugin's position tag; a number the user set
/// or changed by hand is left alone.
/// </summary>
public static class OverwriteRules
{
    public static MappedMetadata Apply(MappedMetadata incoming, ExistingValues existing, OverwritePolicy policy, bool bareNumberIsTrack = false)
    {
        var replace = policy == OverwritePolicy.Replace;
        // A book number with no series tags at all is, by default, taken as the user's own. With the setting on it is taken as a track number
        // from the file (audio files carry one), but only when the source knows the book's number.
        var owned = PluginOwnsSeries(existing)
            || (bareNumberIsTrack && incoming.IndexNumber is not null && !existing.Tags.Any(SeriesTags.IsPluginTag));
        var writeSeries = replace || owned;

        var series = incoming.SeriesName is null ? null : new SeriesRef(incoming.SeriesName, incoming.SeriesPosition, incoming.SeriesPositionEnd);
        var index = writeSeries ? incoming.IndexNumber ?? (owned ? null : existing.IndexNumber) : existing.IndexNumber;
        var tags = writeSeries ? SeriesTags.Replace(existing.Tags, series) : existing.Tags.ToArray();

        return incoming with
        {
            IndexNumber = index,
            SeriesName = writeSeries ? incoming.SeriesName : null,
            SeriesPosition = writeSeries ? incoming.SeriesPosition : null,
            SeriesPositionEnd = writeSeries ? incoming.SeriesPositionEnd : null,
            Tags = tags,
            Overview = PickText(existing.Overview, incoming.Overview, replace),
            ProductionYear = replace ? incoming.ProductionYear ?? existing.ProductionYear : existing.ProductionYear ?? incoming.ProductionYear,
            Genres = replace ? (incoming.Genres.Count > 0 ? incoming.Genres : existing.Genres) : Union(existing.Genres, incoming.Genres),
            People = replace ? (incoming.People.Count > 0 ? incoming.People : existing.People) : MergePeople(existing.People, incoming.People),
            Studios = PickNames(existing.Studios, incoming.Studios, replace),
            CommunityRating = replace ? incoming.CommunityRating ?? existing.CommunityRating : existing.CommunityRating ?? incoming.CommunityRating,
        };
    }

    private static bool PluginOwnsSeries(ExistingValues existing)
    {
        if (existing.IndexNumber is not { } index)
        {
            return true;
        }

        return SeriesTags.ReadPosition(existing.Tags) is { } position && decimal.Floor(position) == index;
    }

    /// <summary>Whichever list has real (non-blank) names: the incoming one when replacing, the existing one otherwise.</summary>
    private static IReadOnlyList<string> PickNames(IReadOnlyList<string> existing, IReadOnlyList<string> incoming, bool replace)
    {
        var current = existing.Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
        var fresh = incoming.Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
        return replace ? (fresh.Count > 0 ? fresh : current) : (current.Count > 0 ? current : fresh);
    }

    private static string? PickText(string? existing, string? incoming, bool replace)
    {
        var keep = !string.IsNullOrWhiteSpace(existing) ? existing : null;
        return replace ? incoming ?? keep : keep ?? incoming;
    }

    private static List<string> Union(IEnumerable<string> existing, IEnumerable<string> incoming)
        => existing.Concat(incoming).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static List<PersonRef> MergePeople(IReadOnlyList<PersonRef> existing, IReadOnlyList<PersonRef> incoming)
    {
        var result = new List<PersonRef>();
        foreach (var role in new[] { PersonRole.Author, PersonRole.Narrator })
        {
            var kept = existing.Where(person => person.Role == role).ToList();
            result.AddRange(kept.Count > 0 ? kept : incoming.Where(person => person.Role == role));
        }

        return result;
    }
}
