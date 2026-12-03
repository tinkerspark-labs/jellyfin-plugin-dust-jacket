using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public sealed class CreditStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private static readonly Guid BookOne = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BookTwo = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dj-test-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _warnings = new();

    private string FilePath => Path.Combine(_folder, "data", "credits.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    private CreditStore Open() => new(FilePath, _warnings.Add);

    private static Dictionary<BookDetail, Credit> One(BookDetail detail, string print, CreditKind kind = CreditKind.Added)
        => new() { [detail] = new Credit(DataSource.Audnexus, kind, print, Now) };

    [Fact]
    public void A_record_survives_a_restart()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Summary, "p1"));
        store.Flush();

        var credit = Assert.Single(Open().All()[BookOne][BookDetail.Summary]);

        Assert.Equal(new Credit(DataSource.Audnexus, CreditKind.Added, "p1", Now), credit);
        Assert.Empty(_warnings);
    }

    [Fact]
    public void Recording_another_detail_keeps_the_ones_already_there()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Summary, "p1"));

        store.Record(BookOne, One(BookDetail.Year, "p2"));

        Assert.Equal(new[] { BookDetail.Summary, BookDetail.Year }, store.All()[BookOne].Keys.OrderBy(d => d));
    }

    [Fact]
    public void A_newer_value_comes_first_and_the_earlier_one_is_kept()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Rating, "p1"));

        store.Record(BookOne, One(BookDetail.Rating, "p2", CreditKind.Updated));

        Assert.Equal(new[] { "p2", "p1" }, store.All()[BookOne][BookDetail.Rating].Select(c => c.Print));
    }

    [Fact]
    public void The_same_value_is_held_once_and_only_a_few_values_are_kept()
    {
        var store = Open();
        foreach (var print in new[] { "p1", "p2", "p1", "p3", "p4", "p5" })
        {
            store.Record(BookOne, One(BookDetail.Rating, print));
        }

        Assert.Equal(new[] { "p5", "p4", "p3", "p1" }, store.All()[BookOne][BookDetail.Rating].Select(c => c.Print));
    }

    [Fact]
    public void Recording_nothing_writes_nothing()
    {
        var store = Open();
        store.Record(BookOne, new Dictionary<BookDetail, Credit>());
        store.Flush();

        Assert.False(File.Exists(FilePath));
        Assert.Empty(store.All());
    }

    [Fact]
    public void A_waiting_credit_can_be_given_its_value_later()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Cover, string.Empty));

        store.Seal(BookOne, BookDetail.Cover, "c1");
        store.Flush();

        Assert.Equal("c1", Assert.Single(Open().All()[BookOne][BookDetail.Cover]).Print);
    }

    [Fact]
    public void Only_credits_still_waiting_for_their_value_are_listed()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Cover, string.Empty));
        store.Record(BookOne, One(BookDetail.Summary, "p1"));
        store.Record(BookTwo, One(BookDetail.Cover, "c2"));

        var waiting = Assert.Single(store.Waiting(BookDetail.Cover));

        Assert.Equal((BookOne, new Credit(DataSource.Audnexus, CreditKind.Added, string.Empty, Now)), waiting);
        store.Seal(BookOne, BookDetail.Cover, "c1");
        Assert.Empty(store.Waiting(BookDetail.Cover));
    }

    [Fact]
    public void A_waiting_credit_can_be_given_up_without_losing_the_others()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Cover, "c1"));
        store.Record(BookOne, One(BookDetail.Cover, string.Empty));
        store.Record(BookTwo, One(BookDetail.Cover, string.Empty));
        store.Flush();

        store.GiveUp(BookOne, BookDetail.Cover);
        store.GiveUp(BookTwo, BookDetail.Cover);
        store.Flush();

        var saved = Open().All();
        Assert.Equal("c1", Assert.Single(saved[BookOne][BookDetail.Cover]).Print);
        Assert.Equal(new[] { BookOne }, saved.Keys);
    }

    [Fact]
    public void Forgotten_books_are_dropped_and_others_stay()
    {
        var store = Open();
        store.Record(BookOne, One(BookDetail.Summary, "p1"));
        store.Record(BookTwo, One(BookDetail.Summary, "p2"));
        store.Flush();

        store.Forget(new[] { BookOne });
        store.Flush();

        Assert.Equal(new[] { BookTwo }, Open().All().Keys);
    }

    [Theory]
    [InlineData("not json {")]
    [InlineData("null")]
    [InlineData("""{"Books":null}""")]
    public void A_damaged_file_is_set_aside_and_the_record_starts_empty(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);

        var store = Open();

        Assert.Empty(store.All());
        Assert.Single(_warnings);
        Assert.Equal(content, File.ReadAllText(FilePath + ".bad"));
        store.Record(BookOne, One(BookDetail.Summary, "p1"));
        store.Flush();
        Assert.Single(Open().All());
    }

    [Fact]
    public async Task Many_records_at_once_are_all_kept()
    {
        var store = Open();
        var books = Enumerable.Range(0, 200).Select(_ => Guid.NewGuid()).ToList();

        await Task.WhenAll(books.Select((book, i) => Task.Run(() =>
        {
            store.Record(book, One(BookDetail.Summary, "p" + i));
            if (i % 10 == 0)
            {
                store.Flush();
            }
        })));
        store.Flush();

        Assert.Equal(200, Open().All().Count);
        Assert.Empty(_warnings);
    }

    [Fact]
    public void A_file_that_cannot_be_written_warns_and_is_tried_again()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "data"), "a file where the folder should be");
        var store = Open();
        store.Record(BookOne, One(BookDetail.Summary, "p1"));

        store.Flush();
        store.Flush();
        Assert.Single(_warnings);

        File.Delete(Path.Combine(_folder, "data"));
        store.Flush();
        Assert.Single(Open().All());
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_left_alone_and_taken_in_once_it_can()
    {
        var first = Open();
        first.Record(BookOne, One(BookDetail.Summary, "p1"));
        first.Flush();
        var content = File.ReadAllText(FilePath);

        CreditStore store;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = Open();
            store.Record(BookTwo, One(BookDetail.Summary, "p2"));
            store.Record(BookOne, One(BookDetail.Summary, "p3"));
            store.Flush();
            store.Flush();
        }

        Assert.Equal(content, File.ReadAllText(FilePath));
        Assert.Single(_warnings);

        store.Flush();
        var saved = Open().All();
        Assert.Equal(new[] { "p3", "p1" }, saved[BookOne][BookDetail.Summary].Select(c => c.Print));
        Assert.Equal("p2", Assert.Single(saved[BookTwo][BookDetail.Summary]).Print);
    }
}
