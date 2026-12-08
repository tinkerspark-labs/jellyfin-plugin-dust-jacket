namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// A series name and, when known, the book's place in it (may be fractional, such as 3.5). A collection of several books has the first
/// one as <see cref="Position"/> and the last as <see cref="PositionEnd"/>.
/// </summary>
public sealed record SeriesRef(string Name, decimal? Position, decimal? PositionEnd = null);
