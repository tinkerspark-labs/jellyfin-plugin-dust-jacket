using System.Net;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Looks a book up on Audnexus by ASIN. Every lookup is cached, spaced by the rate limiter and sent with a descriptive
/// User-Agent. It backs off on 429 and 5xx answers and on network errors, and gives up after a few tries. It never throws
/// for service problems; they come back as an error result. There is no key to protect: Audnexus needs none.
/// </summary>
public sealed class AudnexusClient
{
    private readonly HttpClient _http;
    private readonly Func<AudnexusClientOptions> _optionsSource;
    private readonly IRateLimiter _limiter;
    private readonly TimedCache<string, AudnexusParseResult> _cache;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly FailureMemory _down;

    public AudnexusClient(
        HttpClient http,
        AudnexusClientOptions options,
        IRateLimiter limiter,
        TimedCache<string, AudnexusParseResult> cache,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<DateTimeOffset>? now = null)
        : this(http, () => options, limiter, cache, delay, now)
    {
    }

    /// <summary>The settings are read at each call, so a change made on the server applies without a restart.</summary>
    public AudnexusClient(
        HttpClient http,
        Func<AudnexusClientOptions> optionsSource,
        IRateLimiter limiter,
        TimedCache<string, AudnexusParseResult> cache,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<DateTimeOffset>? now = null)
    {
        _http = http;
        _optionsSource = optionsSource;
        _limiter = limiter;
        _cache = cache;
        _delay = delay ?? Task.Delay;
        _down = new FailureMemory(now);
    }

    public async Task<AudnexusParseResult> GetBookAsync(string asin, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = _optionsSource();
        if (!AsinResolver.IsAsin(asin))
        {
            return Error("INVALID_ASIN", "Not a valid ASIN.");
        }

        var key = options.BaseUrl.TrimEnd('/') + "|" + options.Region + "/" + asin;
        if (_cache.TryGet(key, out var cached))
        {
            return cached;
        }

        if (_down.Paused)
        {
            return Error("SERVICE_PAUSED", "The service failed a moment ago and is left alone for a while.");
        }

        var url = options.BaseUrl.TrimEnd('/') + "/books/" + Uri.EscapeDataString(asin) + "?region=" + Uri.EscapeDataString(options.Region);
        var answer = await PoliteGet.SendAsync(
            _http,
            url,
            options.UserAgent,
            new RetryPolicy(options.MaxRetries, options.MaxRetryDelay, options.ServerErrorBackoff),
            _limiter,
            _delay,
            body => AudnexusParser.Parse(body).Error?.RetryAfterSeconds,
            cancellationToken).ConfigureAwait(false);

        if (answer.Failure is not null)
        {
            _down.Failed(options.FailurePause);
        }

        switch (answer.Failure)
        {
            case "NETWORK_ERROR":
                return Error(answer.Failure, "The service could not be reached.");
            case "RATE_LIMIT_EXCEEDED":
                return Error(answer.Failure, "The service asked us to slow down.");
            case "SERVER_ERROR":
                return Error(answer.Failure, "The service had a problem.");
        }

        if (answer.Status == HttpStatusCode.OK)
        {
            var parsed = AudnexusParser.Parse(answer.Body);
            if (parsed.Book is not null)
            {
                _cache.Set(key, parsed, options.SuccessTtl);
            }

            return parsed;
        }

        if (answer.Status == HttpStatusCode.NotFound)
        {
            var parsed = AudnexusParser.Parse(answer.Body);
            var result = parsed.Error is { Code: not "INVALID_RESPONSE" } ? parsed : Error("NOT_FOUND", "No such book.");
            _cache.Set(key, result, options.NegativeTtl);
            return result;
        }

        return Error("HTTP_" + (int)answer.Status!, "Unexpected answer from the service.");
    }

    private static AudnexusParseResult Error(string code, string message) => new(null, new AudnexusError(code, message, null));
}
