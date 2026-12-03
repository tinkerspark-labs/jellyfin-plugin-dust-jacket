namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// One detail across the library. <paramref name="Added"/> and <paramref name="Updated"/> are the books whose current value
/// Dust Jacket supplied. For the series, <paramref name="Have"/> counts books in a series and <paramref name="Missing"/> those of
/// them without a number.
/// </summary>
public sealed record DetailRow(BookDetail Detail, int Have, int Added, int Updated, int Missing, IReadOnlyList<BookRef> MissingBooks);
