using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AsinResolverTests
{
    [Fact]
    public void Existing_provider_id_wins_over_everything_else()
    {
        var asin = AsinResolver.Resolve("B0TESTAAAA", new[] { "B0TESTBBBB" }, "/media/Author/Book [B0TESTCCCC]/Book.m4b");
        Assert.Equal("B0TESTAAAA", asin);
    }

    [Fact]
    public void Embedded_tag_is_used_when_there_is_no_provider_id()
    {
        var asin = AsinResolver.Resolve(null, new[] { "Some Album", "B0TESTBBBB" }, "/media/Author/Book/Book.m4b");
        Assert.Equal("B0TESTBBBB", asin);
    }

    [Fact]
    public void Asin_in_square_brackets_in_the_file_name_is_found()
    {
        var asin = AsinResolver.Resolve(null, Array.Empty<string?>(), "/media/Author/Book/Book [B0TESTCCCC].m4b");
        Assert.Equal("B0TESTCCCC", asin);
    }

    [Fact]
    public void Asin_in_a_folder_name_is_found_with_windows_separators()
    {
        var asin = AsinResolver.Resolve(null, Array.Empty<string?>(), @"D:\Books\Author\Book (B0TESTDDDD)\Book.m4b");
        Assert.Equal("B0TESTDDDD", asin);
    }

    [Fact]
    public void An_invalid_provider_id_is_ignored_and_the_next_source_is_used()
    {
        var asin = AsinResolver.Resolve("not-an-asin", Array.Empty<string?>(), "/media/Book [B0TESTEEEE]/Book.m4b");
        Assert.Equal("B0TESTEEEE", asin);
    }

    [Fact]
    public void Nothing_found_returns_null()
    {
        Assert.Null(AsinResolver.Resolve(null, new string?[] { null, "" }, "/media/Author/Plain Title/Plain Title.m4b"));
    }

    [Fact]
    public void An_ordinary_upper_case_word_is_not_mistaken_for_an_asin()
    {
        Assert.Null(AsinResolver.Resolve(null, Array.Empty<string?>(), "/media/BACKGROUND/BROTHERHOOD.m4b"));
    }

    [Fact]
    public void A_longer_token_that_merely_contains_an_asin_shape_is_not_matched()
    {
        Assert.Null(AsinResolver.Resolve(null, Array.Empty<string?>(), "/media/XB0TESTFFFFX/Book.m4b"));
    }

    [Theory]
    [InlineData("B0TESTAAAA", true)]
    [InlineData("1000000001", true)]
    [InlineData("100000001X", true)]
    [InlineData("10000000011", false)]
    [InlineData("100000001", false)]
    [InlineData("1000000X01", false)]
    [InlineData(" B0TESTAAAA ", false)]
    [InlineData("b0testaaaa", false)]
    [InlineData("B0TESTAAA", false)]
    [InlineData("B0TESTAAAAA", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsAsin_accepts_only_a_bare_valid_asin(string? text, bool expected)
    {
        Assert.Equal(expected, AsinResolver.IsAsin(text));
    }

    [Fact]
    public void An_all_digit_id_already_on_the_book_is_used()
    {
        Assert.Equal("1000000001", AsinResolver.Resolve("1000000001", Array.Empty<string?>(), "/media/Book/Book.m4b"));
    }

    [Theory]
    [InlineData("/media/Author/Book [1000000001].m4b")]
    [InlineData("/media/Author/Book (100000001X)/Book.m4b")]
    public void An_all_digit_id_in_brackets_in_the_path_is_found(string path)
    {
        Assert.NotNull(AsinResolver.Resolve(null, Array.Empty<string?>(), path));
    }

    [Theory]
    [InlineData("/media/Author/Book 1000000001.m4b")]
    [InlineData("/media/1000000001/Book.m4b")]
    [InlineData("/media/Author/Book [10000000011].m4b")]
    public void A_bare_number_in_a_name_or_path_is_not_taken_for_an_id(string path)
    {
        Assert.Null(AsinResolver.Resolve(null, new[] { "1000000001" }, path));
    }

    [Fact]
    public void A_lower_case_asin_is_not_accepted()
    {
        Assert.Null(AsinResolver.Resolve(null, Array.Empty<string?>(), "/media/Book [b0testgggg]/Book.m4b"));
    }

    [Theory]
    [InlineData("AU", "au")]
    [InlineData("gb", "uk")]
    [InlineData("US", "us")]
    [InlineData("NZ", "us")]
    [InlineData(null, "us")]
    public void A_new_install_gets_the_store_of_the_metadata_country(string? country, string region)
    {
        Assert.Equal(region, AudibleRegions.ForCountry(country));
    }
}
