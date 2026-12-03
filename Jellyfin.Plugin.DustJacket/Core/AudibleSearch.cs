namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>One edition listed by an Audible search.</summary>
public sealed record AudibleCandidate(
    string Asin,
    string Title,
    string? Subtitle,
    IReadOnlyList<string> Authors,
    IReadOnlyList<string> Narrators,
    int? RuntimeMinutes);

/// <summary>A search answer. <see cref="TotalResults"/> can be larger than the number of editions shown.</summary>
public sealed record AudibleSearchResult(IReadOnlyList<AudibleCandidate> Candidates, int TotalResults);
