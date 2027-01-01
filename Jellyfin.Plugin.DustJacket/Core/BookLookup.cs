namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>What is known about a book before looking it up.</summary>
public sealed record BookQuery(string? ProviderId, string? Name, string? Album, string? Path, bool UseSidecar)
{
    /// <summary>Whether Audible's catalogue may be used (a search for books without an ASIN, and filling what is missing).</summary>
    public bool UseAudible { get; init; }

    public IReadOnlyList<string> Authors { get; init; } = Array.Empty<string>();

    public IReadOnlyList<string> Narrators { get; init; } = Array.Empty<string>();

    public int? RuntimeMinutes { get; init; }
}

/// <summary>
/// Finds everything the sources know about one book: the user's <c>metadata.json</c> next to it, Audnexus by ASIN, and Audible's
/// catalogue (a strict title and author search when there is no ASIN, and whatever the others leave empty); each can be switched
/// off. Field by field the user's file wins, then Audnexus, then Audible. The file alone is enough when there is no ASIN or the
/// services cannot answer. Returns null when no source knows anything.
/// </summary>
public sealed class BookLookup
{
    private const string SidecarName = "metadata.json";

    private readonly AudnexusClient _client;
    private readonly Func<string, string?> _readFile;
    private readonly Action<string, string>? _onServiceError;
    private readonly AudibleClient? _audible;
    private readonly Action<string, string>? _onNoMatch;

    public BookLookup(AudnexusClient client, Func<string, string?> readFile, Action<string, string>? onServiceError = null, AudibleClient? audible = null, Action<string, string>? onNoMatch = null)
    {
        _onNoMatch = onNoMatch;
        _client = client;
        _readFile = readFile;
        _onServiceError = onServiceError;
        _audible = audible;
    }

    public async Task<SourceBook?> FindAsync(BookQuery query, CancellationToken cancellationToken)
    {
        var sidecar = ReadSidecar(query)?.Cleaned().From(DataSource.YourFiles);
        var audible = query.UseAudible ? _audible : null;
        // An id given as such (on the item, else in the user's file) counts in any ASIN form; free text only in the safer forms.
        var onBook = AsinResolver.IsAsin(query.ProviderId?.Trim());
        var given = onBook ? query.ProviderId : sidecar?.Asin;
        var explicitAsin = AsinResolver.Resolve(given, Array.Empty<string?>(), null);
        // An id stored on the book can be stale (several files of one folder once got the same id); the ASIN in the file's own name is
        // the more specific evidence and wins over it.
        if (onBook && AsinResolver.FromFileName(query.Path) is { } fromName)
        {
            explicitAsin = fromName;
        }

        var asin = explicitAsin ?? AsinResolver.Resolve(null, new[] { query.Name, query.Album }, query.Path);
        var searched = false;
        if (asin is null && audible is not null)
        {
            asin = await SearchAsync(audible, query, sidecar, cancellationToken).ConfigureAwait(false);
            searched = asin is not null;
        }

        var (found, known) = await FromAsinAsync(asin, sidecar, audible, cancellationToken).ConfigureAwait(false);
        if (asin is not null && explicitAsin is null && !searched && !known && audible is not null)
        {
            // A number found in a folder or title (a print ISBN, say) that no store knows is not an ASIN: search by title instead.
            asin = await SearchAsync(audible, query, sidecar, cancellationToken).ConfigureAwait(false);
            searched = asin is not null;
            (found, _) = await FromAsinAsync(asin, sidecar, audible, cancellationToken).ConfigureAwait(false);
        }

        if (found is null)
        {
            return null;
        }

        // The id used for the lookup is the book's ASIN, whatever a source or the user's file says.
        var used = asin ?? found.Asin;
        var origins = new Dictionary<BookDetail, DataSource>(found.Origins);
        if (used is not null && !onBook)
        {
            origins[BookDetail.AudibleId] = searched ? DataSource.AudibleSearch : DataSource.YourFiles;
        }

        return found with { Asin = used, Origins = origins };
    }

    /// <summary>What the user's file and the services know about one ASIN. <c>known</c> is true when a service had the book.</summary>
    private async Task<(SourceBook? Found, bool Known)> FromAsinAsync(string? asin, SourceBook? sidecar, AudibleClient? audible, CancellationToken cancellationToken)
    {
        if (asin is null)
        {
            return (sidecar, false);
        }

        var answer = await _client.GetBookAsync(asin, cancellationToken).ConfigureAwait(false);
        var remote = answer.Book?.Cleaned().From(DataSource.Audnexus);
        if (remote is null)
        {
            _onServiceError?.Invoke(asin, answer.Error?.Code ?? "UNKNOWN");
        }

        var found = sidecar is null ? remote : BookCombiner.Combine(sidecar, remote);
        var known = remote is not null;

        // Audible is asked only when something is still missing, so a complete answer costs it no request.
        if (audible is not null && (found is null || IsIncomplete(found)))
        {
            var extra = (await audible.GetBookAsync(asin, cancellationToken).ConfigureAwait(false))?.Cleaned().From(DataSource.Audible);
            if (extra is not null)
            {
                known = true;
                found = found is null ? extra : BookCombiner.Combine(found, extra);
            }
        }

        return (found, known);
    }

    /// <summary>
    /// Whether any value the plugin writes is still missing. No series counts too: Audnexus can lack one that Audible has, so a
    /// standalone book costs one Audible request (then cached).
    /// </summary>
    private static bool IsIncomplete(SourceBook book)
        => book.Authors.Count == 0
            || book.Narrators.Count == 0
            || book.Genres.Count == 0
            || book.ReleaseYear is null
            || book.Rating is null
            || book.SeriesPrimary?.Position is null
            || string.IsNullOrWhiteSpace(book.Description)
            || string.IsNullOrWhiteSpace(book.Publisher)
            || string.IsNullOrWhiteSpace(book.ImageUrl);

    /// <summary>Finds the ASIN by title and author. The user's file is the better description of the book, when there is one.</summary>
    private async Task<string?> SearchAsync(AudibleClient audible, BookQuery query, SourceBook? sidecar, CancellationToken cancellationToken)
    {
        var title = new[] { sidecar?.Title, query.Album, query.Name }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
        var authors = sidecar is { Authors.Count: > 0 } ? sidecar.Authors : query.Authors;
        var narrators = sidecar is { Narrators.Count: > 0 } ? sidecar.Narrators : query.Narrators;
        var author = authors.FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        if (title is null || author is null)
        {
            return null;
        }

        var result = await audible.SearchAsync(title, author, cancellationToken).ConfigureAwait(false);
        var match = result is null ? null : AudibleMatcher.Match(new MatchQuery(title, authors, narrators, query.RuntimeMinutes), result);
        if (match is null && result is not null && AudibleMatcher.WithoutBrackets(title) is { } shorter)
        {
            // Audible's title has no phrase such as "(A Full Cast Production)", which file names carry: when nothing fits, ask again without it, once.
            result = await audible.SearchAsync(shorter, author, cancellationToken).ConfigureAwait(false);
            match = result is null ? null : AudibleMatcher.Match(new MatchQuery(shorter, authors, narrators, query.RuntimeMinutes), result);
        }

        if (match is null)
        {
            _onNoMatch?.Invoke(title, result is null ? "the service did not answer" : AudibleMatcher.WhyNot(new MatchQuery(title, authors, narrators, query.RuntimeMinutes), result));
        }

        return match;
    }

    private SourceBook? ReadSidecar(BookQuery query)
    {
        if (!query.UseSidecar || string.IsNullOrEmpty(query.Path))
        {
            return null;
        }

        var folder = System.IO.Path.GetDirectoryName(query.Path);
        return string.IsNullOrEmpty(folder) ? null : SidecarParser.Parse(_readFile(System.IO.Path.Combine(folder, SidecarName)));
    }
}
