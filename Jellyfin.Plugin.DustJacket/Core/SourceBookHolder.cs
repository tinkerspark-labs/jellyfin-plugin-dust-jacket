namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Lets a cache remember "no such book" (a null book) as well as a book.</summary>
public sealed record SourceBookHolder(SourceBook? Book);
