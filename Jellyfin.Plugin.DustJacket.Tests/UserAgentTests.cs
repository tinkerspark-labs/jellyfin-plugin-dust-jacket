using Jellyfin.Plugin.DustJacket.Core;
using Xunit;

namespace Jellyfin.Plugin.DustJacket.Tests;

public class UserAgentTests
{
    [Fact]
    public void Both_services_are_told_the_version_that_is_running()
    {
        var expected = "JellyfinDustJacket/" + typeof(AudnexusClient).Assembly.GetName().Version!.ToString(3) + " (+https://";

        Assert.StartsWith(expected, new AudnexusClientOptions().UserAgent, StringComparison.Ordinal);
        Assert.StartsWith(expected, new AudibleClientOptions().UserAgent, StringComparison.Ordinal);
    }
}
