namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Where a detail came from.</summary>
public enum DataSource
{
    /// <summary>The user's <c>metadata.json</c>, or an id in a file or folder name.</summary>
    YourFiles,
    Audnexus,
    Audible,

    /// <summary>An Audible id found by title and author search.</summary>
    AudibleSearch,
}
