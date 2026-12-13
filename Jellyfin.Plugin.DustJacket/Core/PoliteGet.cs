using System.Net;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>How patient a client is with a service.</summary>
public sealed record RetryPolicy(int MaxRetries, TimeSpan MaxRetryDelay, TimeSpan Backoff);

/// <summary>Either the service's answer (<see cref="Status"/> and <see cref="Body"/>) or why there is none (<see cref="Failure"/>).</summary>
public sealed record HttpAnswer(HttpStatusCode? Status, string Body, string? Failure);

/// <summary>
/// One well-mannered GET, shared by every source: it waits for the rate limiter before each attempt, sends a descriptive User-Agent,
/// and backs off on 429, 5xx and network errors, giving up after a few tries. Cancellation is passed on; service problems are returned.
/// </summary>
public static class PoliteGet
{
    /// <summary>Who the plugin says it is to every service, with the version that is running.</summary>
    public static readonly string UserAgent = "JellyfinDustJacket/" + typeof(PoliteGet).Assembly.GetName().Version!.ToString(3)
        + " (+https://github.com/tinkerspark-labs/jellyfin-plugin-dust-jacket)";

    public static async Task<HttpAnswer> SendAsync(
        HttpClient http,
        string url,
        string userAgent,
        RetryPolicy policy,
        IRateLimiter limiter,
        Func<TimeSpan, CancellationToken, Task> delay,
        Func<string, int?>? retrySecondsFromBody,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var canRetry = attempt < policy.MaxRetries;
            var backoff = TimeSpan.FromTicks(policy.Backoff.Ticks * (1L << attempt));
            await limiter.WaitAsync(cancellationToken).ConfigureAwait(false);

            HttpStatusCode status;
            string body;
            TimeSpan? headerDelay;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.ParseAdd(userAgent);
                using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
                status = response.StatusCode;
                headerDelay = response.Headers.RetryAfter?.Delta;
                body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                if (!canRetry)
                {
                    return new HttpAnswer(null, string.Empty, "NETWORK_ERROR");
                }

                await delay(backoff, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if ((int)status == 429)
            {
                if (!canRetry)
                {
                    return new HttpAnswer(status, body, "RATE_LIMIT_EXCEEDED");
                }

                var asked = retrySecondsFromBody?.Invoke(body) is { } seconds ? TimeSpan.FromSeconds(seconds) : headerDelay;
                var wait = asked ?? backoff;
                await delay(wait > policy.MaxRetryDelay ? policy.MaxRetryDelay : wait, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if ((int)status >= 500)
            {
                if (!canRetry)
                {
                    return new HttpAnswer(status, body, "SERVER_ERROR");
                }

                await delay(backoff, cancellationToken).ConfigureAwait(false);
                continue;
            }

            return new HttpAnswer(status, body, null);
        }
    }
}
