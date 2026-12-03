using System.Text.Json;

namespace Deckle.Browser;

// The sites where the person turned the ad blocker off, from the site settings,
// because a site broke with it. A site is its registrable domain, so turning it
// off on www.example.com also covers m.example.com: the same people run both.
// Kept as a JSON list of domains in a file; a missing or corrupt file is an
// empty list, never an exception. Nothing here is logged.
public sealed class BlockerOffSites
{
    private readonly HashSet<string> _sites = [];

    public int Count => _sites.Count;

    /// <summary>Whether the blocker is off for the site of this page address. An address
    /// that is not http(s) has no site: the blocker stays as it is.</summary>
    public bool IsOff(string pageUrl) => SiteOf(pageUrl) is { } site && _sites.Contains(site);

    /// <summary>Turns the blocker off or back on for the site of this page address.
    /// False when the address has no site.</summary>
    public bool Set(string pageUrl, bool off)
    {
        if (SiteOf(pageUrl) is not { } site) return false;
        if (off) _sites.Add(site);
        else _sites.Remove(site);
        return true;
    }

    private static string? SiteOf(string pageUrl) =>
        Uri.TryCreate(pageUrl, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0
            ? RegistrableDomain.Of(uri.Host)
            : null;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_sites.Order(StringComparer.Ordinal).ToList()));
        File.Move(temp, path, overwrite: true);
    }

    public static BlockerOffSites Load(string path) => Load(path, out _);

    // failure names the exception that made an existing list unreadable, so
    // the window can log it; null when the list was read or did not exist.
    public static BlockerOffSites Load(string path, out string? failure)
    {
        failure = null;
        var store = new BlockerOffSites();
        try
        {
            if (!File.Exists(path)) return store;
            foreach (string? site in JsonSerializer.Deserialize<List<string?>>(File.ReadAllText(path)) ?? [])
                if (site is { Length: > 0 }) store._sites.Add(site.Trim().ToLowerInvariant());
            return store;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
                                       or NotSupportedException or ArgumentException)
        {
            failure = ex.GetType().Name;
            return new BlockerOffSites();
        }
    }
}
