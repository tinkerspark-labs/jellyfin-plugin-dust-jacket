namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>Jellyfin's book number is a whole number, so a position like 3.5 is stored as 3 and its exact value goes in a tag.</summary>
public static class SeriesIndex
{
    public static int? ToIndexNumber(decimal? position)
    {
        if (position is not { } value)
        {
            return null;
        }

        var whole = decimal.Floor(value);
        return whole is >= 0 and <= int.MaxValue ? (int)whole : null;
    }
}
