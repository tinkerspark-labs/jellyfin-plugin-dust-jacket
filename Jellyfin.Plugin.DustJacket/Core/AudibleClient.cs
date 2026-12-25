using System.Net;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Reads Audible's unofficial catalogue: a book by ASIN, or a search by title and author. Optional, on by default
/// (the user can switch it off; see the terms in <c>README</c> and the settings page). Cached, rate limited, and backing off like every source. Anything that
/// goes wrong gives null.
/// </summary>
public sealed class AudibleClient
{
    private const string Groups = "contributors,media,product_attrs,product_desc,product_extended_attrs,series,rating,category_ladders";

    private readonly HttpClient _http;
    private readonly Func<AudibleClientOptions> _optionsSource;
    private readonly IRateLimiter _limiter;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly FailureMemory _down;
    private readonly TimedCache<string, SourceBookHolder> _books;
    private readonly TimedCache<string, AudibleSearchResult> _searches;

    public AudibleClient(
        HttpClient http,
        Func<AudibleClientOptions> optionsSource,
        IRateLimiter limiter,
        Func<DateTimeOffset>? now = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        TimedCache<string, SourceBookHolder>? books = null,
        TimedCache<string, AudibleSearchResult>? searches = null)
    {
        _http = http;
        _optionsSource = optionsSource;
        _limiter = limiter;
        _delay = delay ?? Task.Delay;
        _down = new FailureMemory(now);
        _books = books ?? new TimedCache<string, SourceBookHolder>(now);
        _searches = searches ?? new TimedCache<string, AudibleSearchResult>(now);
    }

    /// <summary>
    /// The book from the configured store; when that store answered without one (a store that does not sell a book sends an empty
    /// record), once more from the fallback store. A failed request is not repeated there.
    /// </summary>
    public async Task<SourceBook?> GetBookAsync(string asin, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!AsinResolver.IsAsin(asin))
        {
            return null;
        }

        var options = _optionsSource();
        var (book, answered) = await LookupAsync(asin, options, options.ResolveBaseUrl(), cancellationToken).ConfigureAwait(false);
        if (book is null && answered && options.OtherRegion is { } other && options.ResolveBaseUrl(other) != options.ResolveBaseUrl())
        {
            return (await LookupAsync(asin, options, options.ResolveBaseUrl(other), cancellationToken).ConfigureAwait(false)).Book;
        }

        return book;
    }

    /// <summary>One host's answer, and whether it answered at all (a failed request did not).</summary>
    private async Task<(SourceBook? Book, bool Answered)> LookupAsync(string asin, AudibleClientOptions options, string host, CancellationToken cancellationToken)
    {
        var url = host + "/1.0/catalog/products/" + asin + "?response_groups=" + Groups + "&image_sizes=500";
        if (_books.TryGet(url, out var cached))
        {
            return (cached.Book, true);
        }

        var answer = await GetAsync(url, options, cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null || (answer.Status != HttpStatusCode.OK && answer.Status != HttpStatusCode.NotFound))
        {
            return (null, false);
        }

        var book = answer.Status == HttpStatusCode.OK ? AudibleParser.ParseProduct(answer.Body) : null;
        _books.Set(url, new SourceBookHolder(book), book is null ? options.NegativeTtl : options.SuccessTtl);
        return (book, true);
    }

    /// <summary>Searches the configured store; when it finds no edition at all, once more in the fallback store.</summary>
    public async Task<AudibleSearchResult?> SearchAsync(string title, string author, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(author))
        {
            return null;
        }

        var options = _optionsSource();
        var result = await SearchHostAsync(title, author, options, options.ResolveBaseUrl(), cancellationToken).ConfigureAwait(false);
        if (result is { Candidates.Count: 0 } && options.OtherRegion is { } other && options.ResolveBaseUrl(other) != options.ResolveBaseUrl())
        {
            return await SearchHostAsync(title, author, options, options.ResolveBaseUrl(other), cancellationToken).ConfigureAwait(false) ?? result;
        }

        return result;
    }

    private async Task<AudibleSearchResult?> SearchHostAsync(string title, string author, AudibleClientOptions options, string host, CancellationToken cancellationToken)
    {
        var url = host + "/1.0/catalog/products?title=" + Uri.EscapeDataString(title.Trim())
            + "&author=" + Uri.EscapeDataString(author.Trim()) + "&num_results=50&products_sort_by=Relevance&response_groups=" + Groups;
        if (_searches.TryGet(url, out var cached))
        {
            return cached;
        }

        var answer = await GetAsync(url, options, cancellationToken).ConfigureAwait(false);
        var result = answer.Failure is null && answer.Status == HttpStatusCode.OK ? AudibleParser.ParseSearch(answer.Body) : null;
        if (result is not null)
        {
            _searches.Set(url, result, result.Candidates.Count == 0 ? options.NegativeTtl : options.SuccessTtl);
        }

        return result;
    }

    private async Task<HttpAnswer> GetAsync(string url, AudibleClientOptions options, CancellationToken cancellationToken)
    {
        if (_down.Paused)
        {
            return new HttpAnswer(null, string.Empty, "SERVICE_PAUSED");
        }

        var answer = await PoliteGet.SendAsync(
            _http,
            url,
            options.UserAgent,
            new RetryPolicy(options.MaxRetries, options.MaxRetryDelay, options.Backoff),
            _limiter,
            _delay,
            null,
            cancellationToken).ConfigureAwait(false);
        if (answer.Failure is not null)
        {
            _down.Failed(options.FailurePause);
        }

        return answer;
    }
}
