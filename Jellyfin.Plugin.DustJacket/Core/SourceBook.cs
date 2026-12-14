namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>One series entry as a source reports it.</summary>
public sealed record SourceSeries(string? Asin, string Name, decimal? Position, decimal? PositionEnd = null);

/// <summary>What a source (Audnexus, Audible or a metadata.json file) says about a book: the fields the plugin uses.</summary>
public sealed record SourceBook(
    string? Asin,
    string? Title,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Narrators,
    string? Description,
    int? ReleaseYear,
    string? Isbn,
    string? Language,
    string? ImageUrl,
    IReadOnlyList<string> Genres,
    SourceSeries? SeriesPrimary,
    SourceSeries? SeriesSecondary,
    string? Publisher,
    decimal? Rating)
{
    private static readonly IReadOnlyDictionary<BookDetail, DataSource> NoOrigins = new Dictionary<BookDetail, DataSource>();

    /// <summary>Which source supplied each detail the book has. Empty until a source is named with <see cref="From"/>.</summary>
    public IReadOnlyDictionary<BookDetail, DataSource> Origins { get; init; } = NoOrigins;

    private const int MaxName = 500;
    private const int MaxDescription = 20_000;
    private const int MaxListItems = 100;
    private const int MaxAddress = 2048;

    /// <summary>
    /// The same book made safe to store: text has no angle brackets or control characters and a sane length, a cover address is kept only
    /// when it is a web address (http or https), and numbers outside their sensible range are dropped. Where each detail came from is kept.
    /// </summary>
    public SourceBook Cleaned() => this with
    {
        Asin = SourceText.Line(Asin, 32),
        Title = SourceText.Line(Title, MaxName),
        Authors = Names(Authors),
        Narrators = Names(Narrators),
        Description = SourceText.Block(Description, MaxDescription),
        ReleaseYear = ReleaseYear is >= 1000 and <= 2999 ? ReleaseYear : null,
        Isbn = SourceText.Line(Isbn, 32),
        Language = SourceText.Line(Language, 32),
        ImageUrl = WebAddress(ImageUrl),
        Genres = Names(Genres),
        SeriesPrimary = CleanSeries(SeriesPrimary),
        SeriesSecondary = CleanSeries(SeriesSecondary),
        Publisher = SourceText.Line(Publisher, MaxName),
        Rating = Rating is >= 0m and <= 5m ? Rating : null,
    };

    private static List<string> Names(IEnumerable<string> values)
        => values.Take(MaxListItems).Select(value => SourceText.Line(value, MaxName)).OfType<string>().ToList();

    private static string? WebAddress(string? url)
        => url is { Length: <= MaxAddress } && Uri.TryCreate(url, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp) ? url : null;

    private static decimal? Sane(decimal? position) => position is >= 0m and <= 100_000m ? position : null;

    private static SourceSeries? CleanSeries(SourceSeries? series)
        => SourceText.Line(series?.Name, MaxName) is { } name
            ? series! with { Asin = SourceText.Line(series.Asin, 32), Name = name, Position = Sane(series.Position), PositionEnd = Sane(series.PositionEnd) }
            : null;

    /// <summary>
    /// This book with every detail it has marked as coming from <paramref name="source"/>. The Audible id is left to the lookup,
    /// which knows how the id was obtained.
    /// </summary>
    public SourceBook From(DataSource source)
    {
        var has = new[]
        {
            (BookDetail.Series, !string.IsNullOrWhiteSpace(SeriesPrimary?.Name)),
            (BookDetail.Narrator, Narrators.Any(name => !string.IsNullOrWhiteSpace(name))),
            (BookDetail.Summary, !string.IsNullOrWhiteSpace(Description)),
            (BookDetail.Cover, !string.IsNullOrWhiteSpace(ImageUrl)),
            (BookDetail.Year, ReleaseYear is not null),
            (BookDetail.Genres, Genres.Any(name => !string.IsNullOrWhiteSpace(name))),
            (BookDetail.Publisher, !string.IsNullOrWhiteSpace(Publisher)),
            (BookDetail.Rating, Rating is not null),
        };

        return this with { Origins = has.Where(detail => detail.Item2).ToDictionary(detail => detail.Item1, _ => source) };
    }
}
