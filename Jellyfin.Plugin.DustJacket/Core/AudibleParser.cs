using System.Globalization;
using System.Text.Json;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Reads the answers of Audible's unofficial catalogue (shape seen in live answers, 26 Nov 2026). Never throws on bad input.</summary>
public static class AudibleParser
{
    /// <summary>One product. An unknown ASIN comes back as a product with no title, which gives null.</summary>
    public static SourceBook? ParseProduct(string? json) => Read(json, root =>
    {
        if (!root.TryGetProperty("product", out var product) || product.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var asin = JsonText.Of(product, "asin");
        var title = JsonText.Of(product, "title");
        if (asin is null || title is null)
        {
            return null;
        }

        var (primary, secondary) = Series(product);
        return new SourceBook(
            asin,
            title,
            Names(product, "authors").Where(name => !AudibleMatcher.IsRoleEntry(name)).ToList(),
            Names(product, "narrators"),
            HtmlText.ToPlain(JsonText.Of(product, "publisher_summary") ?? JsonText.Of(product, "merchandising_summary")),
            Year(JsonText.Of(product, "release_date") ?? JsonText.Of(product, "issue_date")),
            null,
            JsonText.Of(product, "language"),
            Image(product),
            Genres(product),
            primary,
            secondary,
            JsonText.Of(product, "publisher_name"),
            Rating(product));
    });

    public static AudibleSearchResult? ParseSearch(string? json) => Read(json, root =>
    {
        if (!root.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var candidates = new List<AudibleCandidate>();
        foreach (var product in products.EnumerateArray().Where(p => p.ValueKind == JsonValueKind.Object))
        {
            var asin = JsonText.Of(product, "asin");
            var title = JsonText.Of(product, "title");
            if (asin is not null && title is not null)
            {
                candidates.Add(new AudibleCandidate(
                    asin, title, JsonText.Of(product, "subtitle"), Names(product, "authors"), Names(product, "narrators"), Whole(product, "runtime_length_min")));
            }
        }

        // Count what the service showed, readable or not, so an unreadable entry never looks like "hidden results".
        var shown = products.GetArrayLength();
        var total = Whole(root, "total_results") ?? shown;
        return new AudibleSearchResult(candidates, total > shown ? total : candidates.Count);
    });

    private static T? Read<T>(string? json, Func<JsonElement, T?> read)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object ? read(document.RootElement) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int? Whole(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    private static IEnumerable<JsonElement> Items(JsonElement element, string name)
        => element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object)
            : Enumerable.Empty<JsonElement>();

    private static List<string> Names(JsonElement product, string property)
        => Items(product, property).Select(item => JsonText.Of(item, "name")).Where(name => name is not null).Select(name => name!).ToList();

    private static int? Year(string? date)
        => date is { Length: >= 4 } && int.TryParse(date.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year > 0
            ? year
            : null;

    private static string? Image(JsonElement product)
    {
        if (!product.TryGetProperty("product_images", out var images) || images.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return images.EnumerateObject()
            .Where(image => image.Value.ValueKind == JsonValueKind.String)
            .OrderByDescending(image => int.TryParse(image.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var size) ? size : 0)
            .Select(image => image.Value.GetString())
            .FirstOrDefault();
    }

    /// <summary>The top category of each category ladder.</summary>
    private static List<string> Genres(JsonElement product)
        => Items(product, "category_ladders")
            .Select(ladder => Items(ladder, "ladder").Select(step => JsonText.Of(step, "name")).FirstOrDefault())
            .Where(name => name is not null)
            .Select(name => name!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static decimal? Rating(JsonElement product)
    {
        if (!product.TryGetProperty("rating", out var rating) || rating.ValueKind != JsonValueKind.Object
            || !rating.TryGetProperty("overall_distribution", out var overall) || overall.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return decimal.TryParse(JsonText.Of(overall, "display_average_rating"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var stars)
            && stars > 0m && stars <= 5m
                ? stars
                : null;
    }

    /// <summary>
    /// The main series is the one named like the product's publication name, or the only one. Audible's first entry can be a
    /// collection, so with several and no matching name there is no main series rather than a guess.
    /// </summary>
    private static (SourceSeries? Primary, SourceSeries? Secondary) Series(JsonElement product)
    {
        var all = Items(product, "series")
            .Select(item => (Name: JsonText.Of(item, "title"), Asin: JsonText.Of(item, "asin"), Range: SeriesTextParser.ParseRange(JsonText.Of(item, "sequence"))))
            .Where(item => item.Name is not null)
            .Select(item => new SourceSeries(item.Asin, item.Name!, item.Range.First, item.Range.Last))
            .ToList();

        var publication = JsonText.Of(product, "publication_name");
        var primary = all.FirstOrDefault(series => string.Equals(series.Name, publication, StringComparison.OrdinalIgnoreCase))
            ?? (all.Count == 1 ? all[0] : null);

        // The named series can be a grouping with no position (an "Original Stories" line) while exactly one other series numbers the book.
        if (primary is { Position: null } && all.Where(series => series.Position is not null).ToList() is [var numbered])
        {
            primary = numbered;
        }

        return (primary, primary is null ? null : all.FirstOrDefault(series => series != primary));
    }
}
