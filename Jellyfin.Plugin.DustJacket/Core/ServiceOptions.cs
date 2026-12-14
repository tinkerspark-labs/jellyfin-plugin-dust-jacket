namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The settings every outside service's client has.</summary>
public abstract class ServiceOptions
{
    public string Region { get; init; } = AudibleRegions.Default;

    public string UserAgent { get; init; } = PoliteGet.UserAgent;

    /// <summary>How many times a failed request is tried again.</summary>
    public int MaxRetries { get; init; } = 2;

    public TimeSpan SuccessTtl { get; init; } = TimeSpan.FromDays(7);

    /// <summary>How long "no such book" answers and empty searches are remembered.</summary>
    public TimeSpan NegativeTtl { get; init; } = TimeSpan.FromDays(1);

    /// <summary>How long the service is left alone after a request failed even after its retries.</summary>
    public TimeSpan FailurePause { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>The longest the client will wait because a service asked it to slow down.</summary>
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Pause before the first retry after a server or network error; doubles with each further retry.</summary>
    public TimeSpan Backoff { get; init; }
}
