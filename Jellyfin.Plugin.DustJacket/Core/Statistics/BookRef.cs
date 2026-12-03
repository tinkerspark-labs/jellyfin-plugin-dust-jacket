namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>A book in a list the page can link to.</summary>
public sealed record BookRef(Guid Id, string Name);
