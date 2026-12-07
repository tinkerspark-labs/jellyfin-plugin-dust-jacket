using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Counts the library's audiobooks against the plugin's record. It asks no outside service anything.</summary>
public class StatisticsService
{
    private readonly ILibraryManager _library;
    private readonly LibrarySnapshotReader _reader;
    private readonly CreditStore _credits;

    public StatisticsService(ILibraryManager library, LibrarySnapshotReader reader, CreditStore credits)
    {
        _library = library;
        _reader = reader;
        _credits = credits;
    }

    public StatisticsReport Read()
    {
        SealCovers();

        // Taken before the library is listed, so a book recorded while this runs is never mistaken for a removed one.
        var recorded = _credits.All().Keys.ToList();
        var items = _library.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { BaseItemKind.AudioBook }, Recursive = true })
            .OfType<AudioBook>()
            .ToList();

        // An empty list may only mean the library is unavailable, so the record is left alone then.
        if (items.Count > 0)
        {
            _credits.Forget(recorded.Except(items.Select(item => item.Id)));
        }

        var people = _library.GetPeopleByItems(items.Select(item => item.Id).ToList());
        var books = items
            .Select(item =>
            {
                var values = _reader.Values(item, people.TryGetValue(item.Id, out var found) ? found : Array.Empty<PersonInfo>());
                return LibraryBook.Of(item.Id, item.Name ?? string.Empty, _reader.Snapshot(item, values), values.Tags, item.SeriesName, item.IndexNumber);
            })
            .ToList();

        return StatisticsCalculator.Calculate(books, _credits.All());
    }

    /// <summary>
    /// Gives each downloaded cover its fingerprint once Jellyfin has saved it on the book, and stops waiting for one that was not saved.
    /// </summary>
    public void SealCovers()
    {
        foreach (var (id, waiting) in _credits.Waiting(BookDetail.Cover))
        {
            if (_library.GetItemById(id) is AudioBook item
                && LibrarySnapshotReader.CoverModified(item) is { } modified
                && CoverCredit.IsSaved(waiting, modified))
            {
                var snapshot = BookSnapshot.Of(
                    null, null, Array.Empty<string>(), Array.Empty<string>(), null, null, Array.Empty<string>(), Array.Empty<string>(), null,
                    LibrarySnapshotReader.CoverVersion(item));
                _credits.Seal(id, BookDetail.Cover, snapshot.Prints[BookDetail.Cover]);
            }
            else if (CoverCredit.IsTooLate(waiting, DateTimeOffset.UtcNow))
            {
                _credits.GiveUp(id, BookDetail.Cover);
            }
        }
    }
}
