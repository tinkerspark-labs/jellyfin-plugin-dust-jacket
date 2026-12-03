namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>How many books, and how many details on them, hold a value from one source.</summary>
public sealed record SourceRow(DataSource Source, int Books, int Details);
