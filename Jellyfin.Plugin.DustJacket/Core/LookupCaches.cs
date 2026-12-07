namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>The three lookup caches of the Audnexus and Audible clients, each kept in its own file in <c>folder</c> across restarts.</summary>
public sealed class LookupCaches
{
    private readonly CacheFile<AudnexusParseResult> _audnexusFile;
    private readonly CacheFile<SourceBookHolder> _audibleBooksFile;
    private readonly CacheFile<AudibleSearchResult> _audibleSearchesFile;

    public LookupCaches(string folder, Action<string>? warn = null)
    {
        _audnexusFile = new CacheFile<AudnexusParseResult>(Path.Combine(folder, "audnexus-cache.json"), Audnexus, warn);
        _audibleBooksFile = new CacheFile<SourceBookHolder>(Path.Combine(folder, "audible-books-cache.json"), AudibleBooks, warn);
        _audibleSearchesFile = new CacheFile<AudibleSearchResult>(Path.Combine(folder, "audible-searches-cache.json"), AudibleSearches, warn);
        _audnexusFile.Load();
        _audibleBooksFile.Load();
        _audibleSearchesFile.Load();
    }

    public TimedCache<string, AudnexusParseResult> Audnexus { get; } = new();

    public TimedCache<string, SourceBookHolder> AudibleBooks { get; } = new();

    public TimedCache<string, AudibleSearchResult> AudibleSearches { get; } = new();

    public void Save()
    {
        _audnexusFile.Save();
        _audibleBooksFile.Save();
        _audibleSearchesFile.Save();
    }
}
