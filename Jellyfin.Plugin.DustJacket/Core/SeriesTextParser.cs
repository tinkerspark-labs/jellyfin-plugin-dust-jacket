using System.Globalization;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Turns series text such as "Test Saga #3" into a name and a position.</summary>
public static class SeriesTextParser
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    private static readonly Regex NameAndNumber = new(@"^(?<name>.+?)\s+#(?<number>\d+(\.\d+)?)$", RegexOptions.CultureInvariant);

    private static readonly Regex OnlyANumber = new(@"^#\s*\d+(\.\d+)?$", RegexOptions.CultureInvariant);

    private static readonly Regex PlainNumber = new(@"^\d+(\.\d+)?$", RegexOptions.CultureInvariant);

    public static SeriesRef? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var clean = Spaces.Replace(text.Trim(), " ");
        if (OnlyANumber.IsMatch(clean))
        {
            return null;
        }

        var match = NameAndNumber.Match(clean);
        return match.Success
            ? new SeriesRef(match.Groups["name"].Value, ParsePosition(match.Groups["number"].Value))
            : new SeriesRef(clean, null);
    }

    /// <summary>One plain non-negative number, or null. Ranges such as "1-3" and words are never guessed.</summary>
    public static decimal? ParsePosition(string? text)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed) || !PlainNumber.IsMatch(trimmed))
        {
            return null;
        }

        // A number too big to hold is no position, not an error.
        return decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var position) ? position : null;
    }
}
