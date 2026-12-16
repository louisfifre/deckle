using System.Text.Json;

namespace Deckle.Browser;

public sealed record Bookmark(string Url, string Title, DateTimeOffset AddedAt);

public sealed class Bookmarks
{
    private readonly List<Bookmark> _items = [];

    public int Count => _items.Count;

    public IReadOnlyList<Bookmark> Items => _items;

    public event EventHandler? Changed;

    public static string? KeyOf(string? url) =>
        History.IsRecordable(url) ? new Uri(url!).AbsoluteUri : null;

    public bool Contains(string url) => KeyOf(url) is { } key && _items.Exists(b => b.Url == key);

    public Bookmark? Find(string url) => KeyOf(url) is { } key ? _items.Find(b => b.Url == key) : null;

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

    public bool Remove(string url)
    {
        if (KeyOf(url) is not { } key) return false;
        int index = _items.FindIndex(b => b.Url == key);
        if (index < 0) return false;
        _items.RemoveAt(index);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal void Restore(Bookmark bookmark)
    {
        if (KeyOf(bookmark.Url) is not { } key || _items.Exists(b => b.Url == key)) return;
        _items.Add(bookmark with { Url = key });
    }
}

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
