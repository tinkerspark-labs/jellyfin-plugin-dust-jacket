using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class SeriesCollectionPlannerTests
{
    private static SeriesBook Book(string id, string title, string series, decimal? position) => new(id, title, series, position);

    private static readonly ManagedCollection[] NoCollections = Array.Empty<ManagedCollection>();

    [Fact]
    public void Two_books_of_a_series_make_a_collection_in_exact_order_with_the_half_book_in_place()
    {
        var books = new[]
        {
            Book("b4", "Four", "Test Saga", 4m),
            Book("b35", "Three and a half", "Test Saga", 3.5m),
            Book("b3", "Three", "Test Saga", 3m),
        };

        var plan = SeriesCollectionPlanner.Plan(books, NoCollections);

        var create = Assert.Single(plan.Creates);
        Assert.Equal("Test Saga", create.SeriesName);
        Assert.Equal(new[] { "b3", "b35", "b4" }, create.BookIds);
        Assert.Empty(plan.Rebuilds);
        Assert.Empty(plan.DeleteIds);
    }

    [Fact]
    public void A_series_with_a_single_book_gets_no_collection()
    {
        var plan = SeriesCollectionPlanner.Plan(new[] { Book("b1", "One", "Test Saga", 1m) }, NoCollections);

        Assert.Empty(plan.Creates);
    }

    [Fact]
    public void One_book_split_into_several_files_gets_no_collection()
    {
        var files = Enumerable.Range(1, 12).Select(n => Book("f" + n, "Part " + n, "Test Saga", 1m)).ToArray();

        Assert.Empty(SeriesCollectionPlanner.Plan(files, NoCollections).Creates);
    }

    [Fact]
    public void A_collection_that_already_matches_needs_no_change()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "Test Saga", 2m) };
        var existing = new[] { new ManagedCollection("c1", "Test Saga", new[] { "b1", "b2" }) };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        Assert.Empty(plan.Creates);
        Assert.Empty(plan.Rebuilds);
        Assert.Empty(plan.DeleteIds);
    }

    [Fact]
    public void A_collection_in_the_wrong_order_is_rebuilt()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "Test Saga", 2m) };
        var existing = new[] { new ManagedCollection("c1", "Test Saga", new[] { "b2", "b1" }) };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        var rebuild = Assert.Single(plan.Rebuilds);
        Assert.Equal("c1", rebuild.CollectionId);
        Assert.Equal(new[] { "b1", "b2" }, rebuild.BookIds);
    }

    [Fact]
    public void A_collection_missing_a_book_is_rebuilt_with_it()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "Test Saga", 2m), Book("b3", "Three", "Test Saga", 3m) };
        var existing = new[] { new ManagedCollection("c1", "Test Saga", new[] { "b1", "b2" }) };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        Assert.Equal(new[] { "b1", "b2", "b3" }, Assert.Single(plan.Rebuilds).BookIds);
    }

    [Fact]
    public void A_collection_whose_series_has_fewer_than_two_books_left_is_deleted()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m) };
        var existing = new[] { new ManagedCollection("c1", "Test Saga", new[] { "b1", "b2" }) };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        Assert.Equal(new[] { "c1" }, plan.DeleteIds);
        Assert.Empty(plan.Creates);
    }

    [Fact]
    public void A_collection_for_a_series_no_book_has_any_more_is_deleted()
    {
        var existing = new[] { new ManagedCollection("c1", "Gone Saga", new[] { "b1" }) };

        Assert.Equal(new[] { "c1" }, SeriesCollectionPlanner.Plan(Array.Empty<SeriesBook>(), existing).DeleteIds);
    }

    [Fact]
    public void Series_names_are_matched_ignoring_case_and_spacing()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "  test   saga ", 2m) };
        var existing = new[] { new ManagedCollection("c1", "TEST SAGA", new[] { "b1", "b2" }) };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        Assert.Empty(plan.Creates);
        Assert.Empty(plan.Rebuilds);
        Assert.Empty(plan.DeleteIds);
    }

    [Fact]
    public void The_most_common_spelling_names_a_new_collection()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "test saga", 2m), Book("b3", "Three", "Test Saga", 3m) };

        Assert.Equal("Test Saga", Assert.Single(SeriesCollectionPlanner.Plan(books, NoCollections).Creates).SeriesName);
    }

    [Fact]
    public void A_duplicate_collection_for_the_same_series_is_deleted()
    {
        var books = new[] { Book("b1", "One", "Test Saga", 1m), Book("b2", "Two", "Test Saga", 2m) };
        var existing = new[]
        {
            new ManagedCollection("c1", "Test Saga", new[] { "b1", "b2" }),
            new ManagedCollection("c2", "Test Saga", new[] { "b1" }),
        };

        var plan = SeriesCollectionPlanner.Plan(books, existing);

        Assert.Equal(new[] { "c2" }, plan.DeleteIds);
        Assert.Empty(plan.Rebuilds);
    }

    [Fact]
    public void Books_with_a_blank_series_name_are_ignored()
    {
        var books = new[] { Book("b1", "One", "  ", 1m), Book("b2", "Two", "", 2m) };

        Assert.Empty(SeriesCollectionPlanner.Plan(books, NoCollections).Creates);
    }

    [Fact]
    public void Books_without_a_position_come_last_by_title()
    {
        var books = new[] { Book("bz", "Zeta extra", "Test Saga", null), Book("b1", "One", "Test Saga", 1m), Book("ba", "Alpha extra", "Test Saga", null) };

        Assert.Equal(new[] { "b1", "ba", "bz" }, Assert.Single(SeriesCollectionPlanner.Plan(books, NoCollections).Creates).BookIds);
    }

    [Fact]
    public void Several_series_are_planned_in_name_order()
    {
        var books = new[]
        {
            Book("y1", "Y1", "Yellow Saga", 1m), Book("y2", "Y2", "Yellow Saga", 2m),
            Book("a1", "A1", "Amber Saga", 1m), Book("a2", "A2", "Amber Saga", 2m),
        };

        Assert.Equal(new[] { "Amber Saga", "Yellow Saga" }, SeriesCollectionPlanner.Plan(books, NoCollections).Creates.Select(c => c.SeriesName));
    }
}
