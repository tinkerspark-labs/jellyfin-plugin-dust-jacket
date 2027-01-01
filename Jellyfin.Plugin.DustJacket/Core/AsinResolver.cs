using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Finds the Audible ASIN of a book. Sources in order: an id given as such (on the item or in the user's file), then text in the
/// title or album, then the file path (file and folder names). An ASIN is "B0" plus eight upper-case letters or digits, or ten
/// digits (the last may be X). A plain upper-case word is never mistaken for one, and a number in free text counts only in
/// square or round brackets, so an unmatched book returns null rather than a guess.
/// </summary>
public static class AsinResolver
{
    private static readonly Regex Exact = new("^(B0[0-9A-Z]{8}|[0-9]{9}[0-9X])$", RegexOptions.CultureInvariant);

    private static readonly Regex Embedded = new(
        @"(?<![A-Za-z0-9])B0[0-9A-Z]{8}(?![A-Za-z0-9])|(?<=[\[(])[0-9]{9}[0-9X](?=[\])])",
        RegexOptions.CultureInvariant);

    /// <summary>True only for a bare, valid ASIN (no spaces, upper case).</summary>
    public static bool IsAsin(string? text) => text is not null && Exact.IsMatch(text);

    /// <summary>The ASIN in the last part of a path (the file's own name), never one in a folder above it.</summary>
    public static string? FromFileName(string? path) => Find(string.IsNullOrEmpty(path) ? null : Path.GetFileName(path));

    public static string? Resolve(string? providerId, IEnumerable<string?> tagValues, string? path)
    {
        if (providerId is not null && Exact.IsMatch(providerId.Trim()))
        {
            return providerId.Trim();
        }

        foreach (var tag in tagValues)
        {
            var found = Find(tag);
            if (found is not null)
            {
                return found;
            }
        }

        return Find(path);
    }

    private static string? Find(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var match = Embedded.Match(text);
        return match.Success ? match.Value : null;
    }
}
