using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class AudibleParserTests
{
    [Fact]
    public void A_product_is_read_into_a_source_book()
    {
        var book = Assert.IsType<SourceBook>(AudibleParser.ParseProduct(Fixtures.Read("audible-product.json")));

        Assert.Equal("B0TESTAUDB", book.Asin);
        Assert.Equal("Test Saga: The Second", book.Title);
        Assert.Equal(new[] { "T. A. Writer" }, book.Authors);
        Assert.Equal(new[] { "Audible Narrator" }, book.Narrators);
        Assert.Equal("Bold start & more.\n\nSecond line\nthird.", book.Description);
        Assert.Equal(2012, book.ReleaseYear);
        Assert.Equal("english", book.Language);
        Assert.Equal("https://example.invalid/audible-500.jpg", book.ImageUrl);
        Assert.Equal(new[] { "Fantasy", "Adventure" }, book.Genres);
        Assert.Equal("Audible Test Publisher", book.Publisher);
        Assert.Equal(4.5m, book.Rating);
    }

    [Fact]
    public void The_main_series_is_the_one_named_like_the_publication_not_the_first_listed()
    {
        var book = AudibleParser.ParseProduct(Fixtures.Read("audible-product.json"))!;

        Assert.Equal("Test Saga", book.SeriesPrimary!.Name);
        Assert.Equal(2m, book.SeriesPrimary.Position);
        Assert.Equal("Test Collection", book.SeriesSecondary!.Name);
    }

    [Fact]
    public void A_single_series_is_the_main_one()
    {
        const string json = """{"product":{"asin":"B0TESTAUDB","title":"T","series":[{"title":"Only Saga","sequence":"3.5"}]}}""";

        var book = AudibleParser.ParseProduct(json)!;

        Assert.Equal("Only Saga", book.SeriesPrimary!.Name);
        Assert.Equal(3.5m, book.SeriesPrimary.Position);
    }

    [Fact]
    public void Several_series_with_no_matching_publication_name_are_not_guessed()
    {
        const string json = """{"product":{"asin":"B0TESTAUDB","title":"T","series":[{"title":"A","sequence":"1"},{"title":"B","sequence":"2"}]}}""";

        Assert.Null(AudibleParser.ParseProduct(json)!.SeriesPrimary);
    }

    [Fact]
    public void A_named_series_with_no_position_gives_way_to_the_one_other_series_that_numbers_the_book()
    {
        const string json = """{"product":{"asin":"B0TESTAUDB","title":"T","publication_name":"Grouping","series":[{"title":"Grouping","sequence":""},{"title":"Real Saga","sequence":"1"},{"title":"Other","sequence":""}]}}""";

        var book = AudibleParser.ParseProduct(json)!;

        Assert.Equal("Real Saga", book.SeriesPrimary!.Name);
        Assert.Equal(1m, book.SeriesPrimary.Position);
    }

    [Fact]
    public void A_named_series_with_no_position_stays_when_no_other_series_numbers_the_book()
    {
        const string json = """{"product":{"asin":"B0TESTAUDB","title":"T","publication_name":"Grouping","series":[{"title":"Grouping","sequence":""},{"title":"Other","sequence":""}]}}""";

        var book = AudibleParser.ParseProduct(json)!;

        Assert.Equal("Grouping", book.SeriesPrimary!.Name);
        Assert.Null(book.SeriesPrimary.Position);
    }

    [Theory]
    [InlineData("""{"product":{"asin":"B0TESTAUDB","asset_details":[],"is_vvab":false}}""")]
    [InlineData("""{"product":{}}""")]
    [InlineData("""{"products":[]}""")]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[]")]
    public void An_unknown_book_or_unreadable_answer_gives_nothing(string json)
    {
        Assert.Null(AudibleParser.ParseProduct(json));
    }

    [Fact]
    public void A_search_answer_is_read_with_its_total()
    {
        var result = Assert.IsType<AudibleSearchResult>(AudibleParser.ParseSearch(Fixtures.Read("audible-search.json")));

        Assert.Equal(2, result.TotalResults);
        Assert.Equal(new[] { "B0TESTLONG", "B0TESTSHRT" }, result.Candidates.Select(c => c.Asin));
        Assert.Equal(600, result.Candidates[0].RuntimeMinutes);
        Assert.Equal(new[] { "Long Reader" }, result.Candidates[0].Narrators);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"products":"x"}""")]
    public void An_unreadable_search_answer_gives_nothing(string json)
    {
        Assert.Null(AudibleParser.ParseSearch(json));
    }

    [Theory]
    [InlineData("<p>One</p><p>Two</p>", "One\n\nTwo")]
    [InlineData("A<br>B<br />C", "A\nB\nC")]
    [InlineData("  <i>x</i> &amp; &quot;y&quot; &#8217; ", "x & \"y\" ’")]
    [InlineData("plain", "plain")]
    public void Html_is_turned_into_plain_text(string html, string plain)
    {
        Assert.Equal(plain, HtmlText.ToPlain(html));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<p> </p>")]
    public void Empty_html_gives_no_text(string? html)
    {
        Assert.Null(HtmlText.ToPlain(html));
    }
}
