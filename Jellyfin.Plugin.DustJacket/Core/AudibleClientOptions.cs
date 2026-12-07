namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Settings of the Audible catalogue client.</summary>
public sealed class AudibleClientOptions
{
    /// <summary>Empty means the host of the region. Set it only to point somewhere else, such as a test service.</summary>
    public string BaseUrl { get; init; } = string.Empty;

    public string Region { get; init; } = AudibleRegions.Default;

    public string UserAgent { get; init; } = "JellyfinDustJacket/0.1 (+https://github.com/tinkerspark-labs/jellyfin-plugin-dust-jacket)";

    public int MaxRetries { get; init; } = 2;

    public TimeSpan SuccessTtl { get; init; } = TimeSpan.FromDays(7);

    /// <summary>How long "no such book" and empty search answers are remembered.</summary>
    public TimeSpan NegativeTtl { get; init; } = TimeSpan.FromDays(1);

    /// <summary>How long the service is left alone after a request failed even after its retries.</summary>
    public TimeSpan FailurePause { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(60);

    public TimeSpan Backoff { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>The catalogue host of a region. "au", "us" and "uk" have been tried live; the others follow Audible's web addresses.</summary>
    public string ResolveBaseUrl() => !string.IsNullOrWhiteSpace(BaseUrl)
        ? BaseUrl.Trim().TrimEnd('/')
        : "https://api.audible." + Region.Trim().ToLowerInvariant() switch
        {
            "uk" => "co.uk",
            "ca" => "ca",
            "au" => "com.au",
            "de" => "de",
            "fr" => "fr",
            "es" => "es",
            "it" => "it",
            "jp" => "co.jp",
            "in" => "in",
            _ => "com",
        };
}
