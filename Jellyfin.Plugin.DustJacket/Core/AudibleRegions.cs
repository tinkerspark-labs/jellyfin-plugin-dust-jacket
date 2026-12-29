namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The Audible store regions. One place holds the default, used for Audnexus and for Audible's catalogue.</summary>
public static class AudibleRegions
{
    /// <summary>Australia, for now. Users of another store change the region in the settings page.</summary>
    public const string Default = "au";

    /// <summary>The store for the server's metadata country; the United States when there is none or no store matches.</summary>
    public static string ForCountry(string? country) => country?.Trim().ToUpperInvariant() switch
    {
        "AU" => "au",
        "GB" => "uk",
        "CA" => "ca",
        "DE" => "de",
        "FR" => "fr",
        "ES" => "es",
        "IT" => "it",
        "JP" => "jp",
        "IN" => "in",
        _ => "us",
    };
}
