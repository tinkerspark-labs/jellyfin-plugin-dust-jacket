using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>What is known about a book that has no ASIN.</summary>
public sealed record MatchQuery(string Title, IReadOnlyList<string> Authors, IReadOnlyList<string> Narrators, int? RuntimeMinutes);

/// <summary>
/// Picks the ASIN of a search result only when it cannot reasonably be anything else: the same title and author, the narrator
/// and running time too when they are known, exactly one edition left, and nothing hidden beyond the results shown. Otherwise
/// null: no match is better than the wrong series on a book.
/// </summary>
public static class AudibleMatcher
{
    private static readonly Regex Noise = new(
        @"[\[(]\s*(B0[0-9A-Z]{8}|[0-9]{9}[0-9X]|unabridged)\s*[\])]|[,:]?\s+book\s+\d+(\.\d+)?\s*$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>A role after an author's name, such as "Name - translator": such an entry is not the author.</summary>
    private static readonly Regex RoleSuffix = new(@"\s[-–—]\s", RegexOptions.CultureInvariant);

    private static readonly Regex Brackets = new(@"\s*[(\[][^()\[\]]*[)\]]", RegexOptions.CultureInvariant);

    /// <summary>
    /// The title without its bracketed phrases, such as "(A Full Cast Production)" or "(Dramatized Adaptation)", which file names carry
    /// and Audible's own title usually does not. Null when nothing is left or nothing was removed.
    /// </summary>
    public static string? WithoutBrackets(string title)
    {
        var plain = Regex.Replace(Brackets.Replace(title, string.Empty), @"\s+", " ", RegexOptions.CultureInvariant).Trim();
        return plain.Length == 0 || plain == title.Trim() ? null : plain;
    }

    public static bool IsRoleEntry(string name) => RoleSuffix.IsMatch(name);

    public static string? Match(MatchQuery query, AudibleSearchResult result)
    {
        var title = Key(query.Title);
        var authors = Keys(query.Authors);
        if (title.Length == 0 || authors.Count == 0 || result.TotalResults > result.Candidates.Count)
        {
            return null;
        }

        var narrators = Keys(query.Narrators);
        var fitting = result.Candidates
            .Where(c => Key(c.Title) == title || (c.Subtitle is not null && Key(c.Title + " " + c.Subtitle) == title))
            .Where(c => Keys(c.Authors.Where(name => !IsRoleEntry(name))).Overlaps(authors))
            .Where(c => narrators.Count == 0 || Keys(c.Narrators).Overlaps(narrators))
            .Where(c => query.RuntimeMinutes is not { } mine
                || (c.RuntimeMinutes is { } theirs && Math.Abs(theirs - mine) <= Math.Max(5.0, theirs * 0.02)))
            .Select(c => c.Asin)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return fitting.Count == 1 && AsinResolver.IsAsin(fitting[0]) ? fitting[0] : null;
    }

    private static HashSet<string> Keys(IEnumerable<string> names)
        => names.Select(Key).Where(key => key.Length > 0).ToHashSet(StringComparer.Ordinal);

    /// <summary>Lower-case letters and digits only, without accents, ids, "unabridged" or a trailing "Book N".</summary>
    private static string Key(string text)
    {
        var plain = Noise.Replace(text.Trim(), " ").Trim();
        var result = new StringBuilder(plain.Length);
        foreach (var character in plain.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(character) && CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                result.Append(char.ToLowerInvariant(character));
            }
        }

        return result.ToString();
    }
}
