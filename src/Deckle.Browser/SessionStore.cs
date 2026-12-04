using System.Text.Json;

namespace Deckle.Browser;

// Saves and loads a BrowserSession as JSON in a given file. The write goes to
// a temp file then replaces the target, so a crash never leaves half a file.
// A missing or unreadable file is an empty session, never an exception. A
// damaged one is also copied to "<path>.bad" and reported by Load's setAside.
public static class SessionStore
{
    // PinnedAddress is absent from a file saved before it existed, and from a tab.
    private sealed record Entry(string? Url, string? Title, string? PinnedAddress = null);

    // SelectedIndex counts the pinned sites first, then the tabs; -1 is none.
    // PanelWidth is absent from a file saved before it existed: the default width.
    private sealed record Document(List<Entry>? Pinned, List<Entry>? Tabs, int SelectedIndex, double? PanelWidth = null);

    public static void Save(BrowserSession session, string path)
    {
        List<BrowserItem> all = [.. session.Pinned, .. session.Tabs];
        var document = new Document(
            [.. session.Pinned.Select(i => new Entry(i.Url, i.Title, i.PinnedAddress))],
            [.. session.Tabs.Select(i => new Entry(i.Url, i.Title))],
            all.FindIndex(i => i.Id == session.SelectedId),
            session.PanelWidth);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(document));
        File.Move(temp, path, overwrite: true);
    }

    public static BrowserSession Load(string path) => Load(path, out _);

    // setAside is true when the file existed but could not be parsed (or held
    // "null") and was copied to "<path>.bad" before the empty session returns.
    // A missing file, a read failure or a failed copy is not set aside.
    public static BrowserSession Load(string path, out bool setAside)
    {
        setAside = false;
        try
        {
            var session = new BrowserSession();
            if (!File.Exists(path)) return session;
            Document? document = JsonSerializer.Deserialize<Document>(File.ReadAllText(path));
            if (document is null)
            {
                setAside = SetAside(path);
                return session;
            }

            // An older file has no pinned address: the saved address is it.
            foreach (Entry e in document.Pinned ?? [])
            {
                var site = new BrowserItem(Guid.NewGuid(), e.Url ?? "", e.Title ?? "", true);
                if (!string.IsNullOrEmpty(e.PinnedAddress)) site.PinnedAddress = e.PinnedAddress;
                session.Restore(site);
            }
            foreach (Entry e in document.Tabs ?? [])
                session.Restore(new BrowserItem(Guid.NewGuid(), e.Url ?? "", e.Title ?? "", false));

            if (document.PanelWidth is { } width) session.PanelWidth = width;

            List<BrowserItem> all = [.. session.Pinned, .. session.Tabs];
            if (document.SelectedIndex >= 0 && document.SelectedIndex < all.Count)
                session.RestoreSelection(all[document.SelectedIndex].Id);
            return session;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            setAside = SetAside(path);
            return new BrowserSession();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new BrowserSession();
        }
    }

    // The damaged file is copied, never moved, as the other stores do, and as
    // they do it replaces an earlier copy: one backup, the latest damaged text
    // (JsonSettingsStore). The banner's "was kept" speaks of this one.
    private static bool SetAside(string path)
    {
        try
        {
            File.Copy(path, path + ".bad", overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
