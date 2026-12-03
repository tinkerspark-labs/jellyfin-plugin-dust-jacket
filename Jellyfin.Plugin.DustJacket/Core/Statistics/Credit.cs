namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// One value Dust Jacket supplied for a detail of a book. <paramref name="Print"/> is the fingerprint of that value; it is empty
/// for a cover that has been downloaded but not yet seen on the book.
/// </summary>
public sealed record Credit(DataSource Source, CreditKind Kind, string Print, DateTimeOffset At);
