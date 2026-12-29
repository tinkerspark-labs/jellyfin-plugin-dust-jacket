using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Providers;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Supplies the cover from the same lookup the metadata provider used (cached, so it costs no extra request).</summary>
public class AudiobookImageProvider : IRemoteImageProvider, IHasOrder
{
    private readonly BookLookup _lookup;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly PendingCovers _covers;
    private readonly CreditStore _credits;

    public AudiobookImageProvider(BookLookup lookup, IHttpClientFactory httpClientFactory, PendingCovers covers, CreditStore credits)
    {
        _lookup = lookup;
        _httpClientFactory = httpClientFactory;
        _covers = covers;
        _credits = credits;
    }

    public string Name => "Dust Jacket";

    public int Order => 0;

    public bool Supports(BaseItem item) => item is AudioBook;

    public IEnumerable<ImageType> GetSupportedImages(BaseItem item) => new[] { ImageType.Primary };

    public async Task<IEnumerable<RemoteImageInfo>> GetImages(BaseItem item, CancellationToken cancellationToken)
    {
        if (ProtectedFields.Includes(Plugin.Instance?.Configuration.ProtectedFields, ProtectedFields.Cover))
        {
            return Array.Empty<RemoteImageInfo>();
        }

        // The metadata provider has already stored the ASIN, so no search is needed here; Audible is only a fallback.
        var query = Plugin.Query(
            item.GetProviderId(LibrarySnapshotReader.AudibleProviderId), item.Name, (item as AudioBook)?.Album, item.Path) with
        {
            RuntimeMinutes = item.RunTimeTicks is { } ticks ? (int)Math.Round(TimeSpan.FromTicks(ticks).TotalMinutes) : null,
        };
        var book = await _lookup.FindAsync(query, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(book?.ImageUrl))
        {
            return Array.Empty<RemoteImageInfo>();
        }

        if (book.Origins.TryGetValue(BookDetail.Cover, out var source))
        {
            _covers.Offer(book.ImageUrl, item.Id, source, item.HasImage(ImageType.Primary));
        }

        return new[] { new RemoteImageInfo { ProviderName = Name, Url = book.ImageUrl, Type = ImageType.Primary } };
    }

    public async Task<HttpResponseMessage> GetImageResponse(string url, CancellationToken cancellationToken)
    {
        // Noted before the download, so that the cover is saved after the noted time however quickly Jellyfin writes it.
        var asked = DateTimeOffset.UtcNow;
        var response = await _httpClientFactory.CreateClient(NamedClient.Default).GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            foreach (var (book, credit) in _covers.Downloaded(url, asked))
            {
                _credits.Record(book, new Dictionary<BookDetail, Credit> { [BookDetail.Cover] = credit });
            }
        }

        return response;
    }
}
