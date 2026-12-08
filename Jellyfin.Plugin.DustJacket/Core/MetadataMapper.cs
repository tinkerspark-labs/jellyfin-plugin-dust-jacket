namespace Jellyfin.Plugin.DustJacket.Core;

public enum PersonRole
{
    Author,
    Narrator,
}

public sealed record PersonRef(string Name, PersonRole Role);

/// <summary>What the plugin wants to store on a book, free of Jellyfin types so it can be tested without a server.</summary>
public sealed record MappedMetadata(
    string? Asin,
    int? IndexNumber,
    string? SeriesName,
    decimal? SeriesPosition,
    IReadOnlyList<string> Tags,
    string? Overview,
    int? ProductionYear,
    IReadOnlyList<string> Genres,
    IReadOnlyList<PersonRef> People,
    string? ImageUrl,
    IReadOnlyList<string> Studios,
    float? CommunityRating,
    decimal? SeriesPositionEnd = null);

/// <summary>Turns an Audnexus book into the fields the plugin stores. Only the primary series is used, never the secondary collection.</summary>
public static class MetadataMapper
{
    public static MappedMetadata Map(SourceBook book)
    {
        var primary = book.SeriesPrimary;
        var series = primary is null ? null : new SeriesRef(primary.Name.Trim(), primary.Position, primary.PositionEnd);

        var people = Names(book.Authors).Select(name => new PersonRef(name, PersonRole.Author))
            .Concat(Names(book.Narrators).Select(name => new PersonRef(name, PersonRole.Narrator)))
            .ToList();

        return new MappedMetadata(
            book.Asin,
            SeriesIndex.ToIndexNumber(series?.Position),
            series?.Name,
            series?.Position,
            SeriesTags.Build(series),
            string.IsNullOrWhiteSpace(book.Description) ? null : book.Description.Trim(),
            book.ReleaseYear,
            Names(book.Genres),
            people,
            book.ImageUrl,
            Names(new[] { book.Publisher ?? string.Empty }),
            book.Rating is { } stars ? (float)Math.Round(stars * 2m, 1, MidpointRounding.AwayFromZero) : null,
            series?.PositionEnd);
    }

    private static List<string> Names(IEnumerable<string> values)
        => values.Select(value => value.Trim())
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
