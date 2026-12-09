using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>
/// The metadata provider for audiobooks. On each refresh it looks the book up (a metadata.json file next to it, and Audnexus by ASIN)
/// and returns the series, narrators, summary, year, genres, publisher and rating. It reads the values the book already has first, so
/// what a user set is kept (see <see cref="OverwriteRules"/>).
/// </summary>
public class DustJacketProvider : IRemoteMetadataProvider<AudioBook, SongInfo>, IHasOrder
{
    private const string AudibleProviderId = LibrarySnapshotReader.AudibleProviderId;
    private const string NarratorRole = LibrarySnapshotReader.NarratorRole;

    private readonly BookLookup _lookup;
    private readonly ILibraryManager _library;
    private readonly LibrarySnapshotReader _reader;
    private readonly CreditStore _credits;
    private readonly ILogger<DustJacketProvider> _logger;

    public DustJacketProvider(
        BookLookup lookup, ILibraryManager library, LibrarySnapshotReader reader, CreditStore credits, ILogger<DustJacketProvider> logger)
    {
        _lookup = lookup;
        _library = library;
        _reader = reader;
        _credits = credits;
        _logger = logger;
    }

    public string Name => "Dust Jacket";

    public int Order => 0;

    public async Task<MetadataResult<AudioBook>> GetMetadata(SongInfo info, CancellationToken cancellationToken)
    {
        var none = new MetadataResult<AudioBook>();
        var existingItem = string.IsNullOrEmpty(info.Path) ? null : _library.FindByPath(info.Path, false) as AudioBook;

        info.ProviderIds.TryGetValue(AudibleProviderId, out var providerId);
        var config = Plugin.Instance?.Configuration;
        var existing = _reader.Values(existingItem);
        var authors = Names(existing, PersonRole.Author);
        var query = new BookQuery(
            providerId ?? existingItem?.GetProviderId(AudibleProviderId), info.Name, info.Album, info.Path, config?.UseSidecarFiles ?? true)
        {
            UseAudible = config?.UseAudible ?? false,
            Authors = authors.Count > 0 ? authors : (info.AlbumArtists.Count > 0 ? info.AlbumArtists : info.Artists).ToList(),
            Narrators = Names(existing, PersonRole.Narrator),
            RuntimeMinutes = existingItem?.RunTimeTicks is { } ticks ? (int)Math.Round(TimeSpan.FromTicks(ticks).TotalMinutes) : null,
        };
        var book = await _lookup.FindAsync(query, cancellationToken).ConfigureAwait(false);
        if (book is null)
        {
            return none;
        }

        var policy = config?.OverwritePolicy ?? OverwritePolicy.FillEmptyOnly;
        var mapped = Core.ProtectedFields.Apply(
            OverwriteRules.Apply(MetadataMapper.Map(book), existing, policy), existing, config?.ProtectedFields);
        if (existingItem is not null)
        {
            Record(existingItem, existing, mapped, book);
        }

        var item = new AudioBook
        {
            IndexNumber = mapped.IndexNumber,
            SeriesName = mapped.SeriesName,
            Overview = mapped.Overview,
            ProductionYear = mapped.ProductionYear,
            Genres = mapped.Genres.ToArray(),
            Tags = mapped.Tags.ToArray(),
            Studios = mapped.Studios.ToArray(),
            CommunityRating = mapped.CommunityRating,
        };
        if (config?.UseSourceTitle == true && !string.IsNullOrWhiteSpace(book.Title))
        {
            item.Name = book.Title;
        }

        if (mapped.Asin is not null)
        {
            item.SetProviderId(AudibleProviderId, mapped.Asin);
        }

        var result = new MetadataResult<AudioBook> { HasMetadata = true, Item = item, Provider = Name };
        foreach (var person in mapped.People)
        {
            result.AddPerson(person.Role == PersonRole.Author
                ? new PersonInfo { Name = person.Name, Type = PersonKind.Author }
                : new PersonInfo { Name = person.Name, Type = PersonKind.Actor, Role = NarratorRole });
        }

        return result;
    }

    public Task<IEnumerable<RemoteSearchResult>> GetSearchResults(SongInfo searchInfo, CancellationToken cancellationToken)
        => Task.FromResult<IEnumerable<RemoteSearchResult>>(Array.Empty<RemoteSearchResult>());

    public Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
        => throw new NotSupportedException();

    private static List<string> Names(ExistingValues existing, PersonRole role)
        => existing.People.Where(person => person.Role == role).Select(person => person.Name).ToList();

    /// <summary>Notes for the statistics what this answer adds or changes. A problem here never costs the book its metadata.</summary>
    private void Record(AudioBook item, ExistingValues existing, MappedMetadata answer, SourceBook found)
    {
        try
        {
            var credits = CreditRules.Evaluate(_reader.Snapshot(item, existing), BookSnapshot.From(answer), found.Origins, DateTimeOffset.UtcNow);
            _credits.Record(item.Id, credits);
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Dust Jacket could not record its statistics for a book");
        }
    }
}
