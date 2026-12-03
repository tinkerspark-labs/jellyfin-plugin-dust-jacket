namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>A small in-memory cache whose entries expire, with a size limit so it cannot grow without bound.</summary>
public sealed class TimedCache<TKey, TValue>
    where TKey : notnull
{
    private readonly Func<DateTimeOffset> _now;
    private readonly int _capacity;
    private readonly Dictionary<TKey, Entry> _entries = new();
    private readonly object _gate = new();

    public TimedCache(Func<DateTimeOffset>? now = null, int capacity = 5000)
    {
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _capacity = Math.Max(1, capacity);
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count;
            }
        }
    }

    public bool TryGet(TKey key, out TValue value)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                if (entry.ExpiresAt > _now())
                {
                    value = entry.Value;
                    return true;
                }

                _entries.Remove(key);
            }
        }

        value = default!;
        return false;
    }

    public void Set(TKey key, TValue value, TimeSpan lifetime)
    {
        lock (_gate)
        {
            var now = _now();
            if (!_entries.ContainsKey(key) && _entries.Count >= _capacity)
            {
                MakeRoom(now);
            }

            _entries[key] = new Entry(value, now + lifetime, now);
        }
    }

    private void MakeRoom(DateTimeOffset now)
    {
        foreach (var expired in _entries.Where(pair => pair.Value.ExpiresAt <= now).Select(pair => pair.Key).ToList())
        {
            _entries.Remove(expired);
        }

        if (_entries.Count >= _capacity)
        {
            var oldest = _entries.OrderBy(pair => pair.Value.StoredAt).First().Key;
            _entries.Remove(oldest);
        }
    }

    private readonly record struct Entry(TValue Value, DateTimeOffset ExpiresAt, DateTimeOffset StoredAt);
}
