namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Fields the user told the plugin never to touch. A protected field keeps whatever the book has, even if that is empty, so it is
/// also never filled. Names are stored in the plugin's configuration, so do not rename them.
/// </summary>
public static class ProtectedFields
{
    public const string Series = "Series";
    public const string Description = "Description";
    public const string Year = "Year";
    public const string Genres = "Genres";
    public const string Authors = "Authors";
    public const string Narrators = "Narrators";
    public const string Publisher = "Publisher";
    public const string Rating = "Rating";
    public const string Cover = "Cover";

    public static bool Includes(IReadOnlyCollection<string>? protect, string field)
        => protect?.Contains(field, StringComparer.OrdinalIgnoreCase) == true;

    /// <summary>Returns the answer with every protected field set back to what the book has. Names it does not know are ignored.</summary>
    public static MappedMetadata Apply(MappedMetadata answer, ExistingValues existing, IReadOnlyCollection<string>? protect)
    {
        if (protect is null || protect.Count == 0)
        {
            return answer;
        }

        bool Has(string field) => Includes(protect, field);
        var people = answer.People.Where(p => !Has(p.Role == PersonRole.Author ? Authors : Narrators))
            .Concat(existing.People.Where(p => Has(p.Role == PersonRole.Author ? Authors : Narrators)))
            .OrderBy(p => p.Role)
            .ToList();

        var result = answer with
        {
            People = people,
            Overview = Has(Description) ? existing.Overview : answer.Overview,
            ProductionYear = Has(Year) ? existing.ProductionYear : answer.ProductionYear,
            Genres = Has(Genres) ? existing.Genres : answer.Genres,
            Studios = Has(Publisher) ? existing.Studios : answer.Studios,
            CommunityRating = Has(Rating) ? existing.CommunityRating : answer.CommunityRating,
        };

        return Has(Series)
            ? result with { IndexNumber = existing.IndexNumber, SeriesName = null, SeriesPosition = null, SeriesPositionEnd = null, Tags = existing.Tags }
            : result;
    }
}
