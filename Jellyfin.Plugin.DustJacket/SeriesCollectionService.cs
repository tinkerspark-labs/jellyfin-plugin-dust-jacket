using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Controller.Collections;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>
/// Keeps the series tidy after a scan: for a book whose series tags disagree (Jellyfin only ever adds tags, so a changed series leaves the
/// old ones behind) it asks the source for the current series and rewrites the plugin's own tags; then it keeps one collection per
/// series, with its books added in exact series order. It only touches collections it created itself and tags that start with "Series".
/// </summary>
public class SeriesCollectionService
{
    /// <summary>The provider id that marks a collection as created by this plugin.</summary>
    public const string CollectionMarker = "DustJacket";

    private readonly ILibraryManager _library;
    private readonly ICollectionManager _collections;
    private readonly BookLookup _lookup;
    private readonly ILogger<SeriesCollectionService> _logger;
    private readonly CreditStore _credits;

    public SeriesCollectionService(
        ILibraryManager library, ICollectionManager collections, BookLookup lookup, CreditStore credits, ILogger<SeriesCollectionService> logger)
    {
        _credits = credits;
        _lookup = lookup;
        _library = library;
        _collections = collections;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var books = _library.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { BaseItemKind.AudioBook }, Recursive = true })
            .OfType<AudioBook>()
            .ToList();

        // An empty list may only mean the library is unavailable. Planning from it would delete every collection.
        if (books.Count == 0)
        {
            _logger.LogInformation("No audiobooks found, so series tags and collections are left as they are");
            return;
        }

        var cleaned = 0;
        foreach (var book in books)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await FixConflictingTagsAsync(book, cancellationToken).ConfigureAwait(false))
            {
                cleaned++;
            }
        }

        if (Plugin.Instance?.Configuration.CreateSeriesCollections == false)
        {
            _logger.LogInformation("Series tags checked ({Cleaned} fixed); series collections are switched off", cleaned);
            return;
        }

        var seriesBooks = books.Select(ToSeriesBook).Where(book => book is not null).Select(book => book!).ToList();
        var existing = _library.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { BaseItemKind.BoxSet }, Recursive = true })
            .OfType<BoxSet>()
            .Where(box => !string.IsNullOrEmpty(box.GetProviderId(CollectionMarker)))
            .ToList();

        // Only books that carry the plugin's series tags are the plugin's to arrange. Anything else the user put in a collection stays.
        var tagged = books.Where(book => book.Tags.Any(SeriesTags.IsPluginTag)).Select(book => book.Id).ToHashSet();
        var managed = existing
            .Select(box => new ManagedCollection(
                box.Id.ToString("N"),
                box.GetProviderId(CollectionMarker)!,
                box.GetLinkedChildren().Where(child => tagged.Contains(child.Id)).Select(child => child.Id.ToString("N")).ToList()))
            .ToList();

        var plan = SeriesCollectionPlanner.Plan(seriesBooks, managed);

        foreach (var create in plan.Creates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var options = new CollectionCreationOptions { Name = create.SeriesName, ItemIdList = new[] { create.BookIds[0] } };
            options.ProviderIds[CollectionMarker] = create.SeriesName;
            var created = await _collections.CreateCollectionAsync(options).ConfigureAwait(false);
            await AddInOrderAsync(created.Id, create.BookIds.Skip(1)).ConfigureAwait(false);
        }

        foreach (var rebuild in plan.Rebuilds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var box = existing.First(item => item.Id.ToString("N") == rebuild.CollectionId);
            var current = box.GetLinkedChildren().Select(child => child.Id).Where(tagged.Contains).ToList();
            if (current.Count > 0)
            {
                await _collections.RemoveFromCollectionAsync(box.Id, current).ConfigureAwait(false);
            }

            await AddInOrderAsync(box.Id, rebuild.BookIds).ConfigureAwait(false);
        }

        foreach (var id in plan.DeleteIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var box = existing.First(item => item.Id.ToString("N") == id);
            _library.DeleteItem(box, new DeleteOptions { DeleteFileLocation = false });
        }

        _logger.LogInformation(
            "Series tags checked ({Cleaned} fixed); collections: {Created} created, {Rebuilt} rebuilt, {Deleted} deleted",
            cleaned,
            plan.Creates.Count,
            plan.Rebuilds.Count,
            plan.DeleteIds.Count);
    }

    private async Task<bool> FixConflictingTagsAsync(AudioBook book, CancellationToken cancellationToken)
    {
        // A book the user locked (or whose tags they locked) is left as it is, and so is every book when the series is never to be touched.
        if (ProtectedFields.Includes(Plugin.Instance?.Configuration.ProtectedFields, ProtectedFields.Series) || book.IsLocked || book.LockedFields.Contains(MetadataField.Tags) || !SeriesTags.HasConflicts(book.Tags))
        {
            return false;
        }

        var query = Plugin.Query(book.GetProviderId(LibrarySnapshotReader.AudibleProviderId), book.Name, book.Album, book.Path) with
        {
            RuntimeMinutes = book.RunTimeTicks is { } ticks ? (int)Math.Round(TimeSpan.FromTicks(ticks).TotalMinutes) : null,
        };
        var found = await _lookup.FindAsync(query, cancellationToken).ConfigureAwait(false);
        if (found is null)
        {
            return false;
        }

        var mapped = MetadataMapper.Map(found);
        var series = mapped.SeriesName is null ? null : new SeriesRef(mapped.SeriesName, mapped.SeriesPosition, mapped.SeriesPositionEnd);
        var before = SeriesSnapshot(book);
        book.Tags = SeriesTags.Replace(book.Tags, series);
        await book.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);
        _credits.Record(book.Id, CreditRules.Evaluate(before, SeriesSnapshot(book), found.Origins, DateTimeOffset.UtcNow));
        return true;
    }

    /// <summary>Only the series detail: it is all the tag clean-up changes.</summary>
    private static BookSnapshot SeriesSnapshot(AudioBook book)
        => BookSnapshot.Of(indexNumber: book.IndexNumber, tags: book.Tags);

    /// <summary>Adds the books one at a time: Jellyfin stores them in the order they are added, but not in the order of one big list.</summary>
    private async Task AddInOrderAsync(Guid collectionId, IEnumerable<string> bookIds)
    {
        foreach (var id in bookIds)
        {
            await _collections.AddToCollectionAsync(collectionId, new[] { Guid.Parse(id) }).ConfigureAwait(false);
        }
    }

    /// <summary>The book's series from its tags, or null when it has none or the tags name several series.</summary>
    private static SeriesBook? ToSeriesBook(AudioBook book)
    {
        var names = book.Tags
            .Where(tag => tag.TrimStart().StartsWith(SeriesTags.NamePrefix, StringComparison.Ordinal))
            .Select(tag => tag.TrimStart()[SeriesTags.NamePrefix.Length..].Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return names.Count == 1 ? new SeriesBook(book.Id.ToString("N"), book.Name ?? string.Empty, names[0], SeriesTags.ReadPosition(book.Tags)) : null;
    }
}
