using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesOrderTests
{
    private static readonly Func<(string Title, decimal? Position), decimal?> Pos = b => b.Position;
    private static readonly Func<(string Title, decimal? Position), string> Name = b => b.Title;

    [Fact]
    public void A_half_book_sits_between_its_whole_neighbours()
    {
        var books = new (string, decimal?)[] { ("Four", 4m), ("Three and a half", 3.5m), ("Three", 3m), ("One", 1m) };

        var ordered = SeriesOrder.Sort(books, Pos, Name).Select(b => b.Item1);

        Assert.Equal(new[] { "One", "Three", "Three and a half", "Four" }, ordered);
    }

    [Fact]
    public void Books_without_a_position_come_last_in_title_order()
    {
        var books = new (string, decimal?)[] { ("Zeta extra", null), ("Two", 2m), ("Alpha extra", null), ("One", 1m) };

        var ordered = SeriesOrder.Sort(books, Pos, Name).Select(b => b.Item1);

        Assert.Equal(new[] { "One", "Two", "Alpha extra", "Zeta extra" }, ordered);
    }

    [Fact]
    public void Equal_positions_fall_back_to_title_order_ignoring_case()
    {
        var books = new (string, decimal?)[] { ("b book", 2m), ("A book", 2m) };

        Assert.Equal(new[] { "A book", "b book" }, SeriesOrder.Sort(books, Pos, Name).Select(b => b.Item1));
    }

    [Fact]
    public void Sorting_does_not_change_the_input()
    {
        var books = new (string, decimal?)[] { ("Two", 2m), ("One", 1m) };

        SeriesOrder.Sort(books, Pos, Name);

        Assert.Equal("Two", books[0].Item1);
    }
}
