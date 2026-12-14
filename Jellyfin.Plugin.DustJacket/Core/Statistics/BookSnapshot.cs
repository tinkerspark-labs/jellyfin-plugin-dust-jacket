using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Which details a book has, each as a short fingerprint of its value. Two values that differ only in spacing, letter case or the
/// order of a list have the same fingerprint, so a value can be recognised after Jellyfin has stored it.
/// </summary>
public sealed record BookSnapshot(IReadOnlyDictionary<BookDetail, string> Prints)
{
    /// <summary>A book as it is in the library.</summary>
    public static BookSnapshot From(string? asin, ExistingValues values, string? coverPrint)
        => Of(
            asin, values.IndexNumber, values.Tags, Narrators(values.People), values.Overview, values.ProductionYear, values.Genres,
            values.Studios, values.CommunityRating, coverPrint);

    /// <summary>What a lookup answers with. The cover is not part of it: Jellyfin fetches that separately.</summary>
    public static BookSnapshot From(MappedMetadata answer)
        => Of(
            answer.Asin, answer.IndexNumber, answer.Tags, Narrators(answer.People), answer.Overview, answer.ProductionYear, answer.Genres,
            answer.Studios, answer.CommunityRating, null);

    public static BookSnapshot Of(
        string? asin = null,
        int? indexNumber = null,
        IEnumerable<string>? tags = null,
        IEnumerable<string>? narrators = null,
        string? overview = null,
        int? year = null,
        IEnumerable<string>? genres = null,
        IEnumerable<string>? studios = null,
        float? rating = null,
        string? coverPrint = null)
    {
        var prints = new Dictionary<BookDetail, string>();

        void Add(BookDetail detail, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                prints[detail] = Print(value);
            }
        }

        // A number alone is not a series: audiobook files often carry a track number.
        var trimmed = (tags ?? Array.Empty<string>()).Select(tag => tag.Trim()).ToList();
        if (trimmed.Any(tag => tag.StartsWith(SeriesTags.NamePrefix, StringComparison.Ordinal)))
        {
            Add(BookDetail.Series, List(trimmed.Where(SeriesTags.IsPluginTag)) + "|" + indexNumber?.ToString(CultureInfo.InvariantCulture));
        }

        Add(BookDetail.Narrator, List(narrators ?? Array.Empty<string>()));
        Add(BookDetail.Summary, Text(overview));
        Add(BookDetail.Cover, coverPrint?.Trim());
        Add(BookDetail.AudibleId, Text(asin));
        Add(BookDetail.Year, year?.ToString(CultureInfo.InvariantCulture));
        Add(BookDetail.Genres, List(genres ?? Array.Empty<string>()));
        Add(BookDetail.Publisher, List(studios ?? Array.Empty<string>()));
        Add(BookDetail.Rating, rating?.ToString("0.0", CultureInfo.InvariantCulture));
        return new BookSnapshot(prints);
    }

    private static IEnumerable<string> Narrators(IEnumerable<PersonRef> people)
        => people.Where(person => person.Role == PersonRole.Narrator).Select(person => person.Name);

    private static string Text(string? value)
        => string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string List(IEnumerable<string> values)
        => string.Join('\n', values.Select(Text).Where(value => value.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    private static string Print(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)), 0, 12);
}
