namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>A series name and, when known, the book's place in it (may be fractional, such as 3.5).</summary>
public sealed record SeriesRef(string Name, decimal? Position);
