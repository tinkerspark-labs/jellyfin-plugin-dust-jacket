using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class WithoutBracketsTests
{
    [Theory]
    [InlineData("Test Saga The Tenth Edition (A Full Cast Production) (Unabridged)", "Test Saga The Tenth Edition")]
    [InlineData("Test Tale [Dramatized Adaptation]", "Test Tale")]
    [InlineData("Test (Part) Tale", "Test Tale")]
    public void Bracketed_phrases_are_removed(string title, string expected) => Assert.Equal(expected, AudibleMatcher.WithoutBrackets(title));

    [Theory]
    [InlineData("Test Tale")]
    [InlineData("(Only Brackets)")]
    [InlineData("")]
    public void Nothing_to_remove_or_nothing_left_gives_null(string title) => Assert.Null(AudibleMatcher.WithoutBrackets(title));
}
