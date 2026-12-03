namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>An error body from Audnexus, or a reason the answer could not be read.</summary>
public sealed record AudnexusError(string Code, string? Message, int? RetryAfterSeconds);

/// <summary>Exactly one of <see cref="Book"/> and <see cref="Error"/> is set.</summary>
public sealed record AudnexusParseResult(SourceBook? Book, AudnexusError? Error);
