namespace Deckle.Browser;

public sealed record InstalledApp(string Name, Uri Address, string LinkPath);

public static class InstalledApps
{
    public static IReadOnlyList<InstalledApp> Read(string programsFolder, string browserExe, Func<string, (string Target, string Arguments)?> readLink)
    {
        if (!Directory.Exists(programsFolder)) return [];
        var apps = new List<InstalledApp>();
        foreach (string lnk in Directory.EnumerateFiles(programsFolder, "*.lnk"))
        {
            if (readLink(lnk) is not { } link) continue;
            if (WebApps.AddressFromShortcut(link.Target, link.Arguments, browserExe) is not { } address) continue;
            apps.Add(new InstalledApp(Path.GetFileNameWithoutExtension(lnk), address, lnk));
        }
        return [.. apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
