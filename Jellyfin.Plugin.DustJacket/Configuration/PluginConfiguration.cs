using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.DustJacket.Configuration;

/// <summary>Settings of the plugin. They are read at each lookup, so a change applies without a restart.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>The Audnexus address. Change it to use a self-hosted Audnexus.</summary>
    public string AudnexusBaseUrl { get; set; } = AudnexusClientOptions.PublicBaseUrl;

    /// <summary>The Audible store region used for lookups (us, uk, ca, au, de, fr, es, it, jp, in).</summary>
    public string Region { get; set; } = AudibleRegions.Default;

    /// <summary>A second store asked when a book is not in <see cref="Region"/> (a book sold only in another store). Empty means none.</summary>
    public string FallbackRegion { get; set; } = "us";

    /// <summary>Whether values a book already has are kept (the default) or replaced by the source's.</summary>
    public OverwritePolicy OverwritePolicy { get; set; } = OverwritePolicy.FillEmptyOnly;

    /// <summary>
    /// Whether the book's title is set from the source's. Off by default, because a title comes from the file name. Jellyfin applies a
    /// title from a provider only on "Replace all metadata", and never to a locked title.
    /// </summary>
    public bool UseSourceTitle { get; set; }

    /// <summary>Fields the plugin never touches, not even to fill them (names in <see cref="ProtectedFields"/>).</summary>
    public string[] ProtectedFields { get; set; } = Array.Empty<string>();

    /// <summary>Whether a metadata.json file next to a book (the format Audiobookshelf writes) is used. Its values win over Audnexus.</summary>
    public bool UseSidecarFiles { get; set; } = true;

    /// <summary>
    /// Whether Audible's unofficial catalogue is used: a title and author search for books without an ASIN, and whatever the other
    /// sources leave empty. On by default; see the terms shown in the settings page.
    /// </summary>
    public bool UseAudible { get; set; } = true;

    /// <summary>Not shown in the settings page. Empty means the region's Audible host; set it only to point at a test service.</summary>
    public string AudibleBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Whether a book number with no series tags is taken as a track number from the audio file, and replaced by the source's number.
    /// Off by default: a number typed by hand looks the same.
    /// </summary>
    public bool BookNumberIsTrackNumber { get; set; }

    /// <summary>Whether the plugin keeps one collection per audiobook series.</summary>
    public bool CreateSeriesCollections { get; set; } = true;
}
