using System.Globalization;
using System.Text.Json;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Reads the JSON answer of Audnexus <c>GET /books/{asin}</c>. Never throws on bad input.</summary>
public static class AudnexusParser
{
    public static AudnexusParseResult Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Fail("INVALID_RESPONSE", "Empty answer.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Fail("INVALID_RESPONSE", "The answer is not a JSON object.");
            }

            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                return new AudnexusParseResult(null, ReadError(error));
            }

            var asin = ReadString(root, "asin");
            return asin is null
                ? Fail("INVALID_RESPONSE", "The answer has no ASIN.")
                : new AudnexusParseResult(ReadBook(root, asin), null);
        }
        catch (JsonException)
        {
            return Fail("INVALID_RESPONSE", "The answer is not valid JSON.");
        }
    }

    private static AudnexusParseResult Fail(string code, string message) => new(null, new AudnexusError(code, message, null));

    private static AudnexusError ReadError(JsonElement error)
    {
        int? retry = null;
        if (error.TryGetProperty("details", out var details)
            && details.ValueKind == JsonValueKind.Object
            && details.TryGetProperty("retryAfterSeconds", out var seconds)
            && seconds.ValueKind == JsonValueKind.Number
            && seconds.TryGetInt32(out var value))
        {
            retry = value;
        }

        return new AudnexusError(ReadString(error, "code") ?? "UNKNOWN", ReadString(error, "message"), retry);
    }

    private static SourceBook ReadBook(JsonElement root, string asin) => new(
        asin,
        ReadString(root, "title"),
        ReadNames(root, "authors", null),
        ReadNames(root, "narrators", null),
        ReadString(root, "description"),
        ReadYear(root),
        ReadString(root, "isbn"),
        ReadString(root, "language"),
        ReadString(root, "image"),
        ReadNames(root, "genres", "genre"),
        ReadSeries(root, "seriesPrimary"),
        ReadSeries(root, "seriesSecondary"),
        ReadString(root, "publisherName"),
        ReadRating(root));

    /// <summary>The average rating out of 5 (text or number), or null unless it is above 0 and at most 5.</summary>
    private static decimal? ReadRating(JsonElement root)
    {
        if (!root.TryGetProperty("rating", out var raw))
        {
            return null;
        }

        var text = raw.ValueKind switch
        {
            JsonValueKind.String => raw.GetString(),
            JsonValueKind.Number => raw.GetRawText(),
            _ => null,
        };

        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var rating) && rating > 0m && rating <= 5m ? rating : null;
    }

    private static string? ReadString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        return null;
    }

    /// <summary>Names from a list of objects. With <paramref name="requiredType"/>, entries of another "type" are skipped.</summary>
    private static List<string> ReadNames(JsonElement root, string property, string? requiredType)
    {
        var names = new List<string>();
        if (!root.TryGetProperty(property, out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var type = ReadString(item, "type");
            if (requiredType is not null && type is not null && !string.Equals(type, requiredType, StringComparison.Ordinal))
            {
                continue;
            }

            var name = ReadString(item, "name");
            if (name is not null)
            {
                names.Add(name);
            }
        }

        return names;
    }

    private static int? ReadYear(JsonElement root)
    {
        var text = ReadString(root, "releaseDate");
        return text is not null && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date.Year
            : null;
    }

    private static SourceSeries? ReadSeries(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var series) || series.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var name = ReadString(series, "name");
        if (name is null)
        {
            return null;
        }

        string? position = null;
        if (series.TryGetProperty("position", out var raw))
        {
            position = raw.ValueKind switch
            {
                JsonValueKind.String => raw.GetString(),
                JsonValueKind.Number => raw.GetRawText(),
                _ => null,
            };
        }

        var (first, last) = SeriesTextParser.ParseRange(position);
        return new SourceSeries(ReadString(series, "asin"), name, first, last);
    }
}
