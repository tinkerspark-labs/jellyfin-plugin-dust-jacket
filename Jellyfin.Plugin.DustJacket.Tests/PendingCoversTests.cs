using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class PendingCoversTests
{
    private const string Url = "https://example.invalid/cover.jpg";
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly Guid BookOne = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BookTwo = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Theory]
    [InlineData(false, CreditKind.Added)]
    [InlineData(true, CreditKind.Updated)]
    public void A_downloaded_cover_waits_to_be_seen_on_the_book_it_was_offered_for(bool hadCover, CreditKind kind)
    {
        var covers = new PendingCovers();
        covers.Offer(Url, BookOne, DataSource.Audible, hadCover);

        var waiting = Assert.Single(covers.Downloaded(Url, Now));

        Assert.Equal((BookOne, new Credit(DataSource.Audible, kind, string.Empty, Now)), waiting);
    }

    [Fact]
    public void An_address_nobody_offered_gives_nothing()
        => Assert.Empty(new PendingCovers().Downloaded(Url, Now));

    [Fact]
    public void Books_sharing_a_cover_address_all_wait_and_the_latest_offer_of_a_book_counts()
    {
        var covers = new PendingCovers();
        covers.Offer(Url, BookOne, DataSource.Audible, false);
        covers.Offer(Url, BookTwo, DataSource.Audnexus, false);
        covers.Offer(Url, BookOne, DataSource.Audnexus, true);

        var waiting = covers.Downloaded(Url, Now).OrderBy(w => w.Book).ToList();

        Assert.Equal(new[] { BookOne, BookTwo }, waiting.Select(w => w.Book));
        Assert.Equal(CreditKind.Updated, waiting[0].Credit.Kind);
    }
}
