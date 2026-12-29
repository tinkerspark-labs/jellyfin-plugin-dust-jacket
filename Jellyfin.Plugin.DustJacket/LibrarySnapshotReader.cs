using System.Globalization;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Reads what an audiobook in the library holds, in the plugin's own terms.</summary>
public class LibrarySnapshotReader
{
    public const string AudibleProviderId = "Audible";
    public const string NarratorRole = "Narrator";

    private readonly ILibraryManager _library;

    public LibrarySnapshotReader(ILibraryManager library)
    {
        _library = library;
    }

    /// <summary>The values of a book, or none for a book that is not in the library yet.</summary>
    public ExistingValues Values(AudioBook? item) => Values(item, item is null ? Array.Empty<PersonInfo>() : _library.GetPeople(item));

    /// <summary>The same, with the book's people already read (one query can read them for many books).</summary>
    public ExistingValues Values(AudioBook? item, IEnumerable<PersonInfo> allPeople)
    {
        if (item is null)
        {
            return new ExistingValues(null, null, null, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<PersonRef>(), Array.Empty<string>(), null);
        }

        var people = allPeople
            .Select(person => person.Type == PersonKind.Author
                ? new PersonRef(person.Name, PersonRole.Author)
                : person.Type == PersonKind.Narrator || (person.Type == PersonKind.Actor && string.Equals(person.Role, NarratorRole, StringComparison.OrdinalIgnoreCase))
                    ? new PersonRef(person.Name, PersonRole.Narrator)
                    : null)
            .Where(person => person is not null)
            .Select(person => person!)
            .ToList();

        return new ExistingValues(item.IndexNumber, item.ProductionYear, item.Overview, item.Genres, item.Tags, people, item.Studios, item.CommunityRating);
    }

    public BookSnapshot Snapshot(AudioBook item, ExistingValues values)
        => BookSnapshot.From(item.GetProviderId(AudibleProviderId), values, CoverVersion(item));

    /// <summary>When the book's cover file was written, or null when it has no cover.</summary>
    public static DateTime? CoverModified(BaseItem item)
        => item.HasImage(ImageType.Primary) ? item.GetImageInfo(ImageType.Primary, 0)?.DateModified : null;

    /// <summary>What tells one cover of a book from another.</summary>
    public static string? CoverVersion(BaseItem item)
        => CoverModified(item)?.Ticks.ToString(CultureInfo.InvariantCulture);
}
