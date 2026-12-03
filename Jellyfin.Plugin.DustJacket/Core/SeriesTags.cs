using System.Globalization;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// The tags the plugin writes to carry a series to apps: <c>Series: &lt;name&gt;</c> for grouping and
/// <c>Series Position: &lt;number&gt;</c> for the exact place, which keeps half-books such as 3.5 that the whole-number
/// index cannot hold. Tags that start with either prefix are treated as the plugin's own.
/// </summary>
public static class SeriesTags
{
    public const string NamePrefix = "Series: ";

    public const string PositionPrefix = "Series Position: ";

    public static string[] Build(SeriesRef? series)
    {
        if (series is null)
        {
            return Array.Empty<string>();
        }

        var name = NamePrefix + series.Name;
        return series.Position is { } position
            ? new[] { name, PositionPrefix + position.ToString("0.############################", CultureInfo.InvariantCulture) }
            : new[] { name };
    }

    /// <summary>The exact position from the first clean position tag, or null.</summary>
    public static decimal? ReadPosition(IEnumerable<string> tags)
    {
        foreach (var tag in tags)
        {
            var trimmed = tag.Trim();
            if (trimmed.StartsWith(PositionPrefix.TrimEnd(), StringComparison.Ordinal))
            {
                var position = SeriesTextParser.ParsePosition(trimmed[PositionPrefix.TrimEnd().Length..]);
                if (position is not null)
                {
                    return position;
                }
            }
        }

        return null;
    }

    public static bool IsPluginTag(string tag)
    {
        var trimmed = tag.TrimStart();
        return trimmed.StartsWith(NamePrefix, StringComparison.Ordinal) || trimmed.StartsWith(PositionPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// True when the plugin's series tags disagree with each other: more than one series name or more than one position. Jellyfin only adds
    /// tags, so this is what a book looks like after its series changed. The current series then has to be asked from the source.
    /// </summary>
    public static bool HasConflicts(IEnumerable<string> tags)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var positions = new HashSet<decimal>();
        foreach (var tag in tags.Select(tag => tag.Trim()))
        {
            if (tag.StartsWith(NamePrefix.TrimEnd(), StringComparison.Ordinal))
            {
                names.Add(tag[NamePrefix.TrimEnd().Length..].Trim());
            }
            else if (tag.StartsWith(PositionPrefix.TrimEnd(), StringComparison.Ordinal))
            {
                if (ReadPosition(new[] { tag }) is not { } position)
                {
                    return true;
                }

                positions.Add(position);
            }
        }

        return names.Count > 1 || positions.Count > 1;
    }

    /// <summary>The user's own tags, with the plugin's old series tags swapped for the current ones.</summary>
    public static string[] Replace(IEnumerable<string> existing, SeriesRef? series)
        => existing.Where(tag => !IsPluginTag(tag)).Concat(Build(series)).ToArray();
}
