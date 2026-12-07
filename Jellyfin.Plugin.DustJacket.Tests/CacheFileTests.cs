using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public sealed class CacheFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dust-jacket-test-" + Guid.NewGuid().ToString("N"));
    private readonly FakeClock _clock = new();
    private readonly List<string> _warnings = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    private string FilePath => Path.Combine(_folder, "cache.json");

    private TimedCache<string, AudnexusParseResult> NewCache() => new(() => _clock.Now, 100);

    private CacheFile<AudnexusParseResult> Open(TimedCache<string, AudnexusParseResult> cache) => new(FilePath, cache, _warnings.Add);

    private static AudnexusParseResult Book() => new(
        new SourceBook(
            "B0TESTAAAA", "Test Title", new[] { "An Author" }, new[] { "A Narrator" }, "Summary", 2001, null, "english", "https://example.com/c.jpg",
            new[] { "Fantasy" }, new SourceSeries("B0TESTSER1", "Test Saga", 2.5m), null, "Test Publisher", 4.5m)
        { Origins = new Dictionary<BookDetail, DataSource> { [BookDetail.Series] = DataSource.Audnexus } },
        null);

    [Fact]
    public void A_saved_book_and_a_saved_error_come_back_after_a_restart_with_their_original_expiry()
    {
        var first = NewCache();
        first.Set("a", Book(), TimeSpan.FromDays(7));
        first.Set("b", new AudnexusParseResult(null, new AudnexusError("NOT_FOUND", "No such book.", null)), TimeSpan.FromDays(1));
        Open(first).Save();

        var second = NewCache();
        Open(second).Load();

        Assert.True(second.TryGet("a", out var book));
        Assert.Equal(Book().Book!.Authors, book.Book!.Authors);
        Assert.Equal(2.5m, book.Book.SeriesPrimary!.Position);
        Assert.Equal(DataSource.Audnexus, book.Book.Origins[BookDetail.Series]);
        Assert.True(second.TryGet("b", out var error));
        Assert.Equal("NOT_FOUND", error.Error!.Code);

        _clock.Now += TimeSpan.FromDays(2);
        Assert.False(second.TryGet("b", out _));
        Assert.True(second.TryGet("a", out _));
    }

    [Fact]
    public void An_entry_that_expired_while_the_server_was_off_is_not_brought_back()
    {
        var first = NewCache();
        first.Set("a", Book(), TimeSpan.FromHours(1));
        Open(first).Save();
        _clock.Now += TimeSpan.FromHours(2);

        var second = NewCache();
        Open(second).Load();

        Assert.Equal(0, second.Count);
    }

    [Fact]
    public void Nothing_is_written_until_something_changed()
    {
        var cache = NewCache();
        var file = Open(cache);
        cache.Set("a", Book(), TimeSpan.FromDays(1));
        file.Save();
        File.Delete(FilePath);

        file.Save();
        Assert.False(File.Exists(FilePath));

        cache.Set("b", Book(), TimeSpan.FromDays(1));
        file.Save();
        Assert.True(File.Exists(FilePath));
    }

    [Fact]
    public void Loading_a_file_alone_does_not_make_the_cache_look_changed()
    {
        var first = NewCache();
        first.Set("a", Book(), TimeSpan.FromDays(1));
        Open(first).Save();
        var second = NewCache();
        var file = Open(second);
        file.Load();
        File.Delete(FilePath);

        file.Save();

        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"a\": 1}")]
    [InlineData("[{\"Key\":\"a\",\"Value\":{\"Book\":{\"Authors\":5}},\"ExpiresAt\":\"2099-01-01T00:00:00+00:00\"}]")]
    public void A_damaged_file_gives_an_empty_cache_and_a_warning_and_never_throws(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, content);
        var cache = NewCache();

        Open(cache).Load();

        Assert.Equal(0, cache.Count);
        Assert.Single(_warnings);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_is_reported_once_and_never_throws()
    {
        Directory.CreateDirectory(_folder);
        Directory.CreateDirectory(FilePath);   // a folder where the file should go
        var cache = NewCache();
        cache.Set("a", Book(), TimeSpan.FromDays(1));

        Open(cache).Save();

        Assert.Single(_warnings);
    }
}
