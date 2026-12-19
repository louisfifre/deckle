using System.Text.Json;

namespace Deckle.Browser;

public static class SessionStore
{
    private sealed record Entry(string? Url, string? Title, string? PinnedAddress = null);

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
