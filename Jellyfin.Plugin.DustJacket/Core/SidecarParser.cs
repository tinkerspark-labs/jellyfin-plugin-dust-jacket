using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Reads a <c>metadata.json</c> file in the format Audiobookshelf writes next to a book (checked against its source, version 2.38.0):
/// string lists for authors, narrators, genres and series ("Name #3"), plus publishedYear, publishedDate, publisher, description,
/// isbn, asin and language. Older files keep those inside a "metadata" object. Never throws; gives null when there is nothing to use.
/// </summary>
public static class SidecarParser
{
    /// <summary>The series form the file uses: a space, a hash and the number (any characters except spaces and hashes) at the end.</summary>
    private static readonly Regex SeriesNumber = new(@" #(?<number>[^#\s]+)$", RegexOptions.CultureInvariant);

    private static readonly Regex LeadingYear = new(@"^\d{4}(?!\d)", RegexOptions.CultureInvariant);

    public static SourceBook? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var nested = root.TryGetProperty("metadata", out var inner) && inner.ValueKind == JsonValueKind.Object ? inner : (JsonElement?)null;
            return Read(name => nested is { } n && n.TryGetProperty(name, out var value) ? value
                : root.TryGetProperty(name, out var top) ? top
                : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static SourceBook? Read(Func<string, JsonElement?> get)
    {
        var asin = JsonText.Of(get("asin"));
        var series = Names(get("series")).Select(ReadSeries).Where(entry => entry is not null).Select(entry => entry!).ToList();

        var book = new SourceBook(
            AsinResolver.IsAsin(asin) ? asin : null,
            JsonText.Of(get("title")),
            Names(get("authors")),
            Names(get("narrators")),
            JsonText.Of(get("description")),
            Year(get("publishedYear"), get("publishedDate")),
            JsonText.Of(get("isbn")),
            JsonText.Of(get("language")),
            null,
            Names(get("genres")),
            series.Count > 0 ? series[0] : null,
            series.Count > 1 ? series[1] : null,
            JsonText.Of(get("publisher")),
            null);

        var empty = book.Asin is null && book.Title is null && book.Description is null && book.ReleaseYear is null && book.Isbn is null
            && book.Publisher is null && book.Authors.Count == 0 && book.Narrators.Count == 0 && book.Genres.Count == 0 && book.SeriesPrimary is null;
        return empty ? null : book;
    }

    private static List<string> Names(JsonElement? element)
        => element is { ValueKind: JsonValueKind.Array } list
            ? list.EnumerateArray()
                .Select(item => JsonText.Of(item))
                .Where(name => name is not null)
                .Select(name => name!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : new List<string>();

    private static SourceSeries? ReadSeries(string text)
    {
        var match = SeriesNumber.Match(text);
        var name = (match.Success ? text[..match.Index] : text).Trim();
        var (first, last) = SeriesTextParser.ParseRange(match.Success ? match.Groups["number"].Value : null);
        return name.Length == 0 ? null : new SourceSeries(null, name, first, last);
    }

    private static int? Year(JsonElement? publishedYear, JsonElement? publishedDate)
    {
        var yearText = publishedYear is { ValueKind: JsonValueKind.Number } number ? number.GetRawText() : JsonText.Of(publishedYear);
        if (int.TryParse(yearText, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is > 0 and <= 9999)
        {
            return year;
        }

        var match = LeadingYear.Match(JsonText.Of(publishedDate) ?? string.Empty);
        return match.Success && int.Parse(match.Value, CultureInfo.InvariantCulture) is var fromDate and > 0 ? fromDate : null;
    }
}
