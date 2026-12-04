using System.Text.Json;

namespace Deckle.Browser;

/// <summary>A page kept: its address, the name it is shown under and when it was added (UTC).</summary>
public sealed record Bookmark(string Url, string Title, DateTimeOffset AddedAt);

// The pages kept by Ctrl+D, newest first. Plain state: no window, no web view,
// nothing in it is sent anywhere. Only http and https pages are kept, as for
// the history. An address is kept once: keeping it again updates its title and
// moves it to the top. Saved as JSON by BookmarkStore beside the history; a
// private window never saves its list (the window decides, not this class).
public sealed class Bookmarks
{
    private readonly List<Bookmark> _items = [];

    public int Count => _items.Count;

    /// <summary>The bookmarks, newest first.</summary>
    public IReadOnlyList<Bookmark> Items => _items;

    public event EventHandler? Changed;

    /// <summary>The address as it is kept (normalized), or null when it is not an http or https address.</summary>
    public static string? KeyOf(string? url) =>
        History.IsRecordable(url) ? new Uri(url!).AbsoluteUri : null;

    /// <summary>Whether the address is kept.</summary>
    public bool Contains(string url) => KeyOf(url) is { } key && _items.Exists(b => b.Url == key);

    /// <summary>The kept bookmark of an address, or null.</summary>
    public Bookmark? Find(string url) => KeyOf(url) is { } key ? _items.Find(b => b.Url == key) : null;

    /// <summary>Keeps a page. An address already kept is not added twice: its title is updated (kept when the new
    /// one is blank) and it moves to the top. Returns the bookmark, with <paramref name="added"/> false when the
    /// address was already kept; null when the address is not an http or https one.</summary>
    public Bookmark? Add(string url, string title, DateTimeOffset at, out bool added)
    {
        added = false;
        if (KeyOf(url) is not { } key) return null;
        int index = _items.FindIndex(b => b.Url == key);
        string known = index >= 0 ? _items[index].Title : "";
        string name = string.IsNullOrWhiteSpace(title) ? known : title.Trim();
        var bookmark = new Bookmark(key, name, index >= 0 ? _items[index].AddedAt : at);
        if (index >= 0) _items.RemoveAt(index);
        else added = true;
        _items.Insert(0, bookmark);
        Changed?.Invoke(this, EventArgs.Empty);
        return bookmark;
    }

    /// <summary>Renames a bookmark. An empty or blank name is refused: false, and the old name stays.</summary>
    public bool Rename(string url, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || KeyOf(url) is not { } key) return false;
        int index = _items.FindIndex(b => b.Url == key);
        if (index < 0) return false;
        string trimmed = name.Trim();
        if (_items[index].Title == trimmed) return true;
        _items[index] = _items[index] with { Title = trimmed };
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Removes a bookmark. False when the address was not kept.</summary>
    public bool Remove(string url)
    {
        if (KeyOf(url) is not { } key) return false;
        int index = _items.FindIndex(b => b.Url == key);
        if (index < 0) return false;
        _items.RemoveAt(index);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    // Used by BookmarkStore: a bookmark as it was saved, in file order, no event.
    internal void Restore(Bookmark bookmark)
    {
        if (KeyOf(bookmark.Url) is not { } key || _items.Exists(b => b.Url == key)) return;
        _items.Add(bookmark with { Url = key });
    }
}

// Saves and loads Bookmarks as JSON in a given file, as HistoryStore does: the
// write goes to a temp file then replaces the target. A missing file is an
// empty list; an unreadable one is an empty list too, with the reason (the
// exception's type, never a path, an address or a title) for the caller to log.
public static class BookmarkStore
{
    private sealed record Entry(string? Url, string? Title, DateTimeOffset AddedAt);

    public static void Save(Bookmarks bookmarks, string path)
    {
        List<Entry> entries = [.. bookmarks.Items.Select(b => new Entry(b.Url, b.Title, b.AddedAt))];
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(entries));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Loads the file. <paramref name="reason"/> is null unless the file existed and could not be read.</summary>
    public static Bookmarks Load(string path, out string? reason)
    {
        reason = null;
        var bookmarks = new Bookmarks();
        try
        {
            if (!File.Exists(path)) return bookmarks;
            foreach (Entry e in JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? [])
            {
                if (e.Url is null) continue;
                bookmarks.Restore(new Bookmark(e.Url, e.Title ?? "", e.AddedAt));
            }
            return bookmarks;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            reason = ex.GetType().Name;
            return new Bookmarks();
        }
    }
}
