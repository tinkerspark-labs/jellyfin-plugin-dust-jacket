using Jellyfin.Plugin.DustJacket.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Audiobook metadata for Jellyfin: series, book number, narrators and more from public sources.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Dust Jacket";

    public override Guid Id => Guid.Parse("45f5cbd2-66a2-483a-82e1-3d017459e2da");

    public IEnumerable<PluginPageInfo> GetPages()
    {
        yield return new PluginPageInfo
        {
            Name = "DustJacket",
            DisplayName = "Dust Jacket",
            EnableInMainMenu = true,
            MenuSection = "server",
            MenuIcon = "menu_book",
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
        };
    }
}
