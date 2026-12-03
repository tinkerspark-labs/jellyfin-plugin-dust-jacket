namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The details the statistics count. The numbers are stored in the record file, so new ones go at the end.</summary>
public enum BookDetail
{
    Series,
    Narrator,
    Summary,
    Cover,
    AudibleId,
    Year,
    Genres,
    Publisher,
    Rating,
}
