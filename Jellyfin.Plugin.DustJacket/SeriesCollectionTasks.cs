using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.DustJacket;

/// <summary>Runs the series tidy-up after every library scan.</summary>
public class SeriesCollectionPostScanTask : ILibraryPostScanTask
{
    private readonly SeriesCollectionService _service;

    public SeriesCollectionPostScanTask(SeriesCollectionService service)
    {
        _service = service;
    }

    public async Task Run(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _service.RunAsync(cancellationToken).ConfigureAwait(false);
        progress.Report(100);
    }
}

/// <summary>The same tidy-up as a task you can start by hand under Dashboard, Scheduled Tasks.</summary>
public class SeriesCollectionScheduledTask : IScheduledTask
{
    private readonly SeriesCollectionService _service;

    public SeriesCollectionScheduledTask(SeriesCollectionService service)
    {
        _service = service;
    }

    public string Name => "Dust Jacket: update series collections";

    public string Key => "DustJacketSeriesCollections";

    public string Description => "Fixes outdated series tags and keeps one collection per audiobook series, in series order.";

    public string Category => "Library";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        await _service.RunAsync(cancellationToken).ConfigureAwait(false);
        progress.Report(100);
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => Array.Empty<TaskTriggerInfo>();
}
