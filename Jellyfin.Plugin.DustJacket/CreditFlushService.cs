using Jellyfin.Plugin.DustJacket.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>
/// Every few seconds, and when the server stops, notes the covers that were saved and writes the record if it changed.
/// The lookup caches are written less often (they are large), and when the server stops.
/// </summary>
public class CreditFlushService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CacheInterval = TimeSpan.FromMinutes(2);

    private readonly StatisticsService _statistics;
    private readonly CreditStore _credits;
    private readonly LookupCaches _caches;
    private DateTimeOffset _cachesSaved = DateTimeOffset.UtcNow;
    private readonly ILogger<CreditFlushService> _logger;

    public CreditFlushService(StatisticsService statistics, CreditStore credits, LookupCaches caches, ILogger<CreditFlushService> logger)
    {
        _caches = caches;
        _statistics = statistics;
        _credits = credits;
        _logger = logger;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        Save(true);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                Save();
            }
        }
        catch (OperationCanceledException)
        {
            // The server is stopping.
        }
    }

    private void Save(bool stopping = false)
    {
        // An exception that left a background service would stop the whole server, so nothing may get out of here.
        try
        {
            _statistics.SealCovers();
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Dust Jacket could not check the saved covers");
        }

        try
        {
            _credits.Flush();
        }
        catch (Exception error)
        {
            _logger.LogWarning(error, "Dust Jacket could not save its statistics record");
        }

        if (stopping || DateTimeOffset.UtcNow - _cachesSaved >= CacheInterval)
        {
            _cachesSaved = DateTimeOffset.UtcNow;
            try
            {
                _caches.Save();
            }
            catch (Exception error)
            {
                _logger.LogWarning(error, "Dust Jacket could not save its lookup cache");
            }
        }
    }
}
