using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// Keeps a lookup cache across server restarts: the unexpired entries are written to one JSON file, and read back at start-up with
/// their original expiry. Nothing here throws: a file that cannot be read or written is reported through <c>warn</c> and the cache
/// simply starts empty (or is not saved).
/// </summary>
public sealed class CacheFile<TValue>
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly string _path;
    private readonly TimedCache<string, TValue> _cache;
    private readonly Action<string>? _warn;
    private long _saved = -1;

    public CacheFile(string path, TimedCache<string, TValue> cache, Action<string>? warn = null)
    {
        _path = path;
        _cache = cache;
        _warn = warn;
    }

    public void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return;
            }

            var items = JsonSerializer.Deserialize<List<Item>>(File.ReadAllText(_path), Json);
            foreach (var item in items ?? new List<Item>())
            {
                if (item?.Key is not null)
                {
                    _cache.Restore(item.Key, item.Value, item.ExpiresAt);
                }
            }

            _saved = _cache.Changes;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            _warn?.Invoke("The saved lookup cache could not be read, so it starts empty: " + error.Message);
        }
    }

    /// <summary>Writes the cache if it changed since the last save: to a temporary file first, which then replaces the old one.</summary>
    public void Save()
    {
        if (_cache.Changes == _saved)
        {
            return;
        }

        var entries = _cache.Entries(out var changes);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(entries.Select(entry => new Item(entry.Key, entry.Value, entry.ExpiresAt)), Json));
            File.Move(_path + ".tmp", _path, true);
            _saved = changes;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _warn?.Invoke("The lookup cache could not be saved: " + error.Message);
        }
    }

    private sealed record Item(string Key, TValue Value, DateTimeOffset ExpiresAt);
}
