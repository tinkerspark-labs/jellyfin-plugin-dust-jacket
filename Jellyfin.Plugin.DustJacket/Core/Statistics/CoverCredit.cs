namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Whether a cover the plugin handed to Jellyfin is the one the book now has: its file was written right after the download.</summary>
public static class CoverCredit
{
    private static readonly TimeSpan Before = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan After = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);

    /// <summary>Whether it is time to stop looking: no cover saved from now on would count, and there was time to notice an earlier one.</summary>
    public static bool IsTooLate(Credit waiting, DateTimeOffset now) => now > waiting.At + After + Grace;

    public static bool IsSaved(Credit waiting, DateTime imageModifiedUtc)
    {
        var saved = new DateTimeOffset(DateTime.SpecifyKind(imageModifiedUtc, DateTimeKind.Utc));
        return saved >= waiting.At - Before && saved <= waiting.At + After;
    }
}
