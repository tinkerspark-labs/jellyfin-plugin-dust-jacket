namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The Audible store regions. One place holds the default, used for Audnexus and for Audible's catalogue.</summary>
public static class AudibleRegions
{
    /// <summary>Australia, for now. Users of another store change the region in the settings page.</summary>
    public const string Default = "au";
}
