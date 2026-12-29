using Jellyfin.Plugin.DustJacket.Configuration;
using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Audiobook metadata for Jellyfin: series, book number, narrators and more from public sources.</summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer, IServerConfigurationManager serverConfiguration)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;

        // A first install starts with the store of the server's metadata country; saved settings are never changed.
        if (!File.Exists(ConfigurationFilePath))
        {
            Configuration.Region = AudibleRegions.ForCountry(serverConfiguration.Configuration.MetadataCountryCode);
            SaveConfiguration();
        }
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Dust Jacket";

    public override Guid Id => Guid.Parse("45f5cbd2-66a2-483a-82e1-3d017459e2da");

    /// <summary>A lookup request with the source settings as they are now.</summary>
    public static BookQuery Query(string? providerId, string? name, string? album, string? path)
    {
        var config = Instance?.Configuration ?? new PluginConfiguration();
        return new BookQuery(providerId, name, album, path, config.UseSidecarFiles) { UseAudible = config.UseAudible };
    }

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
