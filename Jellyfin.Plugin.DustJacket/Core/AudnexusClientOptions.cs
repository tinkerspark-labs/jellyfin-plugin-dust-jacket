namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Settings of the Audnexus client. The service address is changeable so a self-hosted Audnexus works.</summary>
public sealed class AudnexusClientOptions
{
    public string BaseUrl { get; init; } = "https://api.audnex.us";

    public string Region { get; init; } = AudibleRegions.Default;

    public string UserAgent { get; init; } = "JellyfinDustJacket/0.1 (+https://github.com/tinkerspark-labs/jellyfin-plugin-dust-jacket)";

    /// <summary>How many times a failed request is tried again.</summary>
    public int MaxRetries { get; init; } = 2;

    public TimeSpan SuccessTtl { get; init; } = TimeSpan.FromDays(7);

    /// <summary>How long "not found" and "not in this region" answers are remembered.</summary>
    public TimeSpan NegativeTtl { get; init; } = TimeSpan.FromDays(1);

    /// <summary>The longest the client will wait because a service asked it to slow down.</summary>
    /// <summary>How long the service is left alone after a request failed even after its retries.</summary>
    public TimeSpan FailurePause { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Pause before the first retry after a server or network error; doubles with each further retry.</summary>
    public TimeSpan ServerErrorBackoff { get; init; } = TimeSpan.FromSeconds(1);
}
