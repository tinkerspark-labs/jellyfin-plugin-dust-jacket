namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Settings of the Audnexus client. The service address is changeable so a self-hosted Audnexus works.</summary>
public sealed class AudnexusClientOptions : ServiceOptions
{
    public const string PublicBaseUrl = "https://api.audnex.us";

    public AudnexusClientOptions() => Backoff = TimeSpan.FromSeconds(1);

    public string BaseUrl { get; init; } = PublicBaseUrl;
}
