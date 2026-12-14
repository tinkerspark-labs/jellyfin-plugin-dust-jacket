using System.Globalization;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// The tags the plugin writes to carry a series to apps: <c>Series: &lt;name&gt;</c> for grouping and
/// <c>Series Position: &lt;number&gt;</c> for the exact place, which keeps half-books such as 3.5 that the whole-number
/// index cannot hold. A collection of several books also gets
/// <see cref="EndPrefix"/>. Tags that start with one of the three prefixes are treated as the plugin's own.
/// </summary>
public static class SeriesTags
{
    public const string NamePrefix = "Series: ";

    public const string PositionPrefix = "Series Position: ";

    /// <summary>Written only for a collection of several books: the last book's number, with <see cref="PositionPrefix"/> holding the first.</summary>
    public const string EndPrefix = "Series Position End: ";

    public static string[] Build(SeriesRef? series)
    {
        if (series is null)
        {
            return Array.Empty<string>();
        }

        var name = NamePrefix + series.Name;
        if (series.Position is not { } position)
        {
            return new[] { name };
        }

        var first = PositionPrefix + Number(position);
        return series.PositionEnd is { } end && end > position ? new[] { name, first, EndPrefix + Number(end) } : new[] { name, first };
    }

    private static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    /// <summary>The last book's number of a collection from the first clean end tag, or null.</summary>
    public static decimal? ReadPositionEnd(IEnumerable<string> tags) => Read(tags, EndPrefix);

    /// <summary>The exact position from the first clean position tag, or null.</summary>
    public static decimal? ReadPosition(IEnumerable<string> tags) => Read(tags, PositionPrefix);

    private static decimal? Read(IEnumerable<string> tags, string prefix)
        => tags.Select(tag => SeriesTextParser.ParsePosition(Value(tag, prefix))).FirstOrDefault(number => number is not null);

    /// <summary>
    /// What follows the prefix, or null for another tag. The prefix includes its space: "Series:Name" is the user's own tag, which
    /// <see cref="Replace"/> keeps, so it must never be read as the plugin's.
    /// </summary>
    private static string? Value(string tag, string prefix)
    {
        var trimmed = tag.TrimStart();
        return trimmed.StartsWith(prefix, StringComparison.Ordinal) ? trimmed[prefix.Length..].Trim() : null;
    }

    public static bool IsPluginTag(string tag)
    {
        var trimmed = tag.TrimStart();
        return trimmed.StartsWith(NamePrefix, StringComparison.Ordinal) || trimmed.StartsWith(PositionPrefix, StringComparison.Ordinal)
            || trimmed.StartsWith(EndPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// True when the plugin's series tags disagree with each other: more than one series name or more than one position. Jellyfin only adds
    /// tags, so this is what a book looks like after its series changed. The current series then has to be asked from the source.
    /// </summary>
    public static bool HasConflicts(IEnumerable<string> tags)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var positions = new HashSet<decimal>();
        var ends = new HashSet<decimal>();
        foreach (var tag in tags)
        {
            if (Value(tag, NamePrefix) is { } name)
            {
                names.Add(name);
            }
            else if (Value(tag, PositionPrefix) is { } first)
            {
                if (SeriesTextParser.ParsePosition(first) is not { } position)
                {
                    return true;
                }

                positions.Add(position);
            }
            else if (Value(tag, EndPrefix) is { } last)
            {
                if (SeriesTextParser.ParsePosition(last) is not { } end)
                {
                    return true;
                }

                ends.Add(end);
            }
        }

        return names.Count > 1 || positions.Count > 1 || ends.Count > 1;
    }

    /// <summary>The user's own tags, with the plugin's old series tags swapped for the current ones.</summary>
    public static string[] Replace(IEnumerable<string> existing, SeriesRef? series)
        => existing.Where(tag => !IsPluginTag(tag)).Concat(Build(series)).ToArray();
}
