using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Shows the Audible ASIN as an editable id on audiobooks, linking to the book's page.</summary>
public class AudibleExternalId : IExternalId
{
    public string ProviderName => "Audible";

    public string Key => LibrarySnapshotReader.AudibleProviderId;

    public ExternalIdMediaType? Type => null;

    public string? UrlFormatString => "https://www.audible.com/pd/{0}";

    public bool Supports(IHasProviderIds item) => item is AudioBook;
}
