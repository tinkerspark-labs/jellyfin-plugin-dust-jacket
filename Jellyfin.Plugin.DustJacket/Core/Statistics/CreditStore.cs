using System.Text.Json;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.DustJacket.Core;

/// <summary>
/// The plugin's record of what it supplied, in one JSON file. Per book and detail the latest few values are kept, newest first:
/// Jellyfin does not apply everything a lookup answers with, so a later value must not erase the credit for the one the book holds.
/// Thread safe. A file that cannot be read or written is reported through <c>warn</c> and never throws.
/// </summary>
public sealed class CreditStore
{
    private const int ValuesKept = 4;

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly object _gate = new();
    private readonly object _writing = new();
    private readonly string _path;
    private readonly Action<string>? _warn;
    private readonly Dictionary<Guid, Dictionary<BookDetail, List<Credit>>> _books;
    private bool _changed;
    private bool _unread;
    private bool _saveFailed;

    public CreditStore(string path, Action<string>? warn = null)
    {
        _path = path;
        _warn = warn;
        var saved = Load(out var error);
        if (saved is null)
        {
            // The file is there but cannot be read just now. Saving over it would lose what it holds.
            _unread = true;
            _warn?.Invoke("The statistics record could not be read, so nothing is saved until it can: " + error);
        }

        _books = saved ?? new();
    }

    public void Record(Guid book, IReadOnlyDictionary<BookDetail, Credit> credits)
    {
        if (credits.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            if (!_books.TryGetValue(book, out var details))
            {
                _books[book] = details = new Dictionary<BookDetail, List<Credit>>();
            }

            foreach (var (detail, credit) in credits)
            {
                if (!details.TryGetValue(detail, out var values))
                {
                    details[detail] = values = new List<Credit>();
                }

                values.RemoveAll(value => value.Print == credit.Print);
                values.Insert(0, credit);
                Trim(values);
            }

            _changed = true;
        }
    }

    /// <summary>Gives a waiting credit (one with an empty fingerprint) the fingerprint of the value the book now holds.</summary>
    public void Seal(Guid book, BookDetail detail, string print)
    {
        lock (_gate)
        {
            if (!_books.TryGetValue(book, out var details) || !details.TryGetValue(detail, out var values))
            {
                return;
            }

            var waiting = values.FindIndex(value => value.Print.Length == 0);
            if (waiting >= 0)
            {
                values[waiting] = values[waiting] with { Print = print };
                _changed = true;
            }
        }
    }

    /// <summary>The credits that still wait for the fingerprint of their value, without copying the record.</summary>
    public IReadOnlyList<(Guid Book, Credit Credit)> Waiting(BookDetail detail)
    {
        var waiting = new List<(Guid, Credit)>();
        lock (_gate)
        {
            foreach (var (book, details) in _books)
            {
                if (details.TryGetValue(detail, out var values) && values.Find(value => value.Print.Length == 0) is { } credit)
                {
                    waiting.Add((book, credit));
                }
            }
        }

        return waiting;
    }

    /// <summary>Drops a waiting credit whose value never reached the book. Credits that have their value stay.</summary>
    public void GiveUp(Guid book, BookDetail detail)
    {
        lock (_gate)
        {
            if (!_books.TryGetValue(book, out var details) || !details.TryGetValue(detail, out var values)
                || values.RemoveAll(value => value.Print.Length == 0) == 0)
            {
                return;
            }

            if (values.Count == 0)
            {
                details.Remove(detail);
            }

            if (details.Count == 0)
            {
                _books.Remove(book);
            }

            _changed = true;
        }
    }

    /// <summary>A copy of the whole record.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>> All()
    {
        lock (_gate)
        {
            return _books.ToDictionary(
                book => book.Key,
                book => (IReadOnlyDictionary<BookDetail, IReadOnlyList<Credit>>)book.Value.ToDictionary(
                    detail => detail.Key, detail => (IReadOnlyList<Credit>)detail.Value.ToArray()));
        }
    }

    public void Forget(IEnumerable<Guid> books)
    {
        lock (_gate)
        {
            foreach (var book in books)
            {
                _changed |= _books.Remove(book);
            }
        }
    }

    /// <summary>Writes the record if it changed: to a temporary file first, which then replaces the old one.</summary>
    public void Flush()
    {
        lock (_writing)
        {
            if (_unread && !TakeInSaved())
            {
                return;
            }

            string text;
            lock (_gate)
            {
                if (!_changed)
                {
                    return;
                }

                text = JsonSerializer.Serialize(new RecordFile(_books), Json);
                _changed = false;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllText(_path + ".tmp", text);
                File.Move(_path + ".tmp", _path, true);
                _saveFailed = false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                lock (_gate)
                {
                    _changed = true;
                }

                // Said once, not on every attempt.
                if (!_saveFailed)
                {
                    _saveFailed = true;
                    _warn?.Invoke("The statistics record could not be saved: " + error.Message);
                }
            }
        }
    }

    private static void Trim(List<Credit> values)
    {
        if (values.Count > ValuesKept)
        {
            values.RemoveRange(ValuesKept, values.Count - ValuesKept);
        }
    }

    /// <summary>Reads a file that could not be read earlier and puts its older values behind the ones recorded since.</summary>
    private bool TakeInSaved()
    {
        var saved = Load(out _);
        if (saved is null)
        {
            return false;
        }

        lock (_gate)
        {
            foreach (var (book, details) in saved)
            {
                if (!_books.TryGetValue(book, out var held))
                {
                    _books[book] = details;
                    continue;
                }

                foreach (var (detail, older) in details)
                {
                    if (!held.TryGetValue(detail, out var values))
                    {
                        held[detail] = older;
                        continue;
                    }

                    values.AddRange(older.Where(old => values.All(value => value.Print != old.Print)).ToList());
                    Trim(values);
                }
            }

            _unread = false;
        }

        return true;
    }

    /// <summary>
    /// The saved record: empty when there is none or it is damaged (then it is set aside), null when the file cannot be read.
    /// </summary>
    private Dictionary<Guid, Dictionary<BookDetail, List<Credit>>>? Load(out string? unreadable)
    {
        unreadable = null;
        try
        {
            if (!File.Exists(_path))
            {
                return new();
            }

            var file = JsonSerializer.Deserialize<RecordFile>(File.ReadAllText(_path), Json);
            if (file?.Books is { } books
                && books.Values.All(details => details is not null
                    && details.Values.All(values => values is not null && values.All(value => value?.Print is not null))))
            {
                return books;
            }

            SetAside("it is empty or incomplete");
        }
        catch (JsonException error)
        {
            SetAside(error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            unreadable = error.Message;
            return null;
        }

        return new();
    }

    private void SetAside(string reason)
    {
        try
        {
            File.Move(_path, _path + ".bad", true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            reason += "; it could not be set aside: " + error.Message;
        }

        _warn?.Invoke("The statistics record is damaged, so a new one is started: " + reason);
    }

    private sealed record RecordFile(Dictionary<Guid, Dictionary<BookDetail, List<Credit>>>? Books);
}
