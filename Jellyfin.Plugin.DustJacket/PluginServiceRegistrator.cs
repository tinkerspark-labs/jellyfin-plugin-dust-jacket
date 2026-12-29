using Jellyfin.Plugin.DustJacket.Core;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Registers the plugin's shared services with the server: the two clients and their caches, the lookup and the statistics.</summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        // What the services answered is kept across restarts, so a restart does not ask them about every book again.
        serviceCollection.AddSingleton(services => new LookupCaches(
            Path.Combine(services.GetRequiredService<IApplicationPaths>().DataPath, "dustjacket"),
            message => services.GetRequiredService<ILogger<LookupCaches>>().LogWarning("{Message}", message)));
        serviceCollection.AddSingleton(services => new AudnexusClient(
            ServiceHttp.Create(),
            CurrentOptions,
            new MinIntervalRateLimiter(TimeSpan.FromSeconds(1)),
            services.GetRequiredService<LookupCaches>().Audnexus));
        serviceCollection.AddSingleton(services => new AudibleClient(
            ServiceHttp.Create(),
            CurrentAudibleOptions,
            new MinIntervalRateLimiter(TimeSpan.FromSeconds(2)),
            books: services.GetRequiredService<LookupCaches>().AudibleBooks,
            searches: services.GetRequiredService<LookupCaches>().AudibleSearches));
        serviceCollection.AddSingleton(services => new BookLookup(
            services.GetRequiredService<AudnexusClient>(),
            SidecarFile.Read,
            (asin, code) => services.GetRequiredService<ILogger<BookLookup>>().LogInformation("Audnexus gave no book for ASIN {Asin}: {Code}", asin, code),
            services.GetRequiredService<AudibleClient>(),
            (_, why) => services.GetRequiredService<ILogger<BookLookup>>().LogInformation("Audible search found no match for a book: {Reason}", why)));
        serviceCollection.AddSingleton<SeriesCollectionService>();

        // The statistics record. It is kept outside the plugin's own folder, which changes with every version.
        serviceCollection.AddSingleton(services => new CreditStore(
            Path.Combine(services.GetRequiredService<IApplicationPaths>().DataPath, "dustjacket", "credits.json"),
            message => services.GetRequiredService<ILogger<CreditStore>>().LogWarning("{Message}", message)));
        serviceCollection.AddSingleton<PendingCovers>();
        serviceCollection.AddSingleton<LibrarySnapshotReader>();
        serviceCollection.AddSingleton<StatisticsService>();
        serviceCollection.AddHostedService<CreditFlushService>();
    }

    private static AudibleClientOptions CurrentAudibleOptions()
    {
        var config = Plugin.Instance?.Configuration;
        return config is null
            ? new AudibleClientOptions()
            : new AudibleClientOptions { BaseUrl = config.AudibleBaseUrl, Region = string.IsNullOrWhiteSpace(config.Region) ? AudibleRegions.Default : config.Region, FallbackRegion = config.FallbackRegion ?? string.Empty };
    }

    private static AudnexusClientOptions CurrentOptions()
    {
        var config = Plugin.Instance?.Configuration;
        if (config is null)
        {
            return new AudnexusClientOptions();
        }

        var baseUrl = string.IsNullOrWhiteSpace(config.AudnexusBaseUrl) ? AudnexusClientOptions.PublicBaseUrl : config.AudnexusBaseUrl.Trim();
        var region = string.IsNullOrWhiteSpace(config.Region) ? AudibleRegions.Default : config.Region.Trim().ToLowerInvariant();
        return new AudnexusClientOptions { BaseUrl = baseUrl, Region = region, FallbackRegion = config.FallbackRegion ?? string.Empty };
    }
}
