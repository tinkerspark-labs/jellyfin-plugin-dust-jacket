using System.Collections.Concurrent;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Remembers for which books a cover address was offered to Jellyfin, so that a download of it can be put down to those books.
/// The credit waits (no fingerprint) until the cover is seen on a book.
/// </summary>
public sealed class PendingCovers
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, (DataSource Source, bool HadCover)>> _offers = new();

    public void Offer(string url, Guid book, DataSource source, bool hadCover)
        => _offers.GetOrAdd(url, _ => new ConcurrentDictionary<Guid, (DataSource, bool)>())[book] = (source, hadCover);

    public IReadOnlyList<(Guid Book, Credit Credit)> Downloaded(string url, DateTimeOffset now)
        => _offers.TryGetValue(url, out var books)
            ? books.Select(offer => (
                    offer.Key,
                    new Credit(offer.Value.Source, offer.Value.HadCover ? CreditKind.Updated : CreditKind.Added, string.Empty, now)))
                .ToList()
            : Array.Empty<(Guid, Credit)>();
}
