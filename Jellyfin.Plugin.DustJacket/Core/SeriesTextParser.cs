using System.Globalization;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Turns series text such as "Test Saga #3" into a name and a position.</summary>
public static class SeriesTextParser
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    private static readonly Regex NameAndNumber = new(@"^(?<name>.+?)\s+#(?<number>\d+(\.\d+)?)(?:\s*[-–—]\s*(?<end>\d+(\.\d+)?))?$", RegexOptions.CultureInvariant);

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
            ? new SeriesRef(match.Groups["name"].Value, ParsePosition(match.Groups["number"].Value), ParseEnd(match.Groups["number"].Value, match.Groups["end"].Value))
            : new SeriesRef(clean, null);
    }

    private static readonly Regex Range = new(@"^(?<first>\d+(\.\d+)?)\s*[-–—]\s*(?<last>\d+(\.\d+)?)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// A position, or a range of books such as "1-3" (also with an en or em dash) as the first and last number. The last is only
    /// returned when it is greater than the first. Words and anything else are never guessed.
    /// </summary>
    public static (decimal? First, decimal? Last) ParseRange(string? text)
    {
        var trimmed = text?.Trim();
        var match = trimmed is null ? Match.Empty : Range.Match(trimmed);
        return match.Success
            ? (ParsePosition(match.Groups["first"].Value), ParseEnd(match.Groups["first"].Value, match.Groups["last"].Value))
            : (ParsePosition(trimmed), null);
    }

    private static decimal? ParseEnd(string first, string last)
        => ParsePosition(last) is { } end && ParsePosition(first) is { } start && end > start ? end : null;

    /// <summary>One plain non-negative number, or null. Use <see cref="ParseRange"/> for ranges such as "1-3". Words are never guessed.</summary>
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
