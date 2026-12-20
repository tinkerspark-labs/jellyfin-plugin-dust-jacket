namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Settings of the Audible catalogue client.</summary>
public sealed class AudibleClientOptions : ServiceOptions
{
    public AudibleClientOptions() => Backoff = TimeSpan.FromSeconds(2);

    /// <summary>Empty means the host of the region. Set it only to point somewhere else, such as a test service.</summary>
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>The catalogue host of a region. "au", "us" and "uk" have been tried live; the others follow Audible's web addresses.</summary>
    public string ResolveBaseUrl(string? region = null) => !string.IsNullOrWhiteSpace(BaseUrl)
        ? BaseUrl.Trim().TrimEnd('/')
        : "https://api.audible." + (region ?? Region).Trim().ToLowerInvariant() switch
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
