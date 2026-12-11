namespace Deckle.FolderMap;

public enum MapFileFamily
{
    Documents,
    Code,
    Web,
    Images,
    Sounds,
    Videos,

    Other,
}

public static class MapFileFamilies
{
    private static readonly Dictionary<string, MapFileFamily> ByExtension = Build(
        (MapFileFamily.Documents, ["md", "txt", "pdf", "docx", "rtf", "odt"]),
        (MapFileFamily.Code, ["cs", "ps1", "psm1", "py", "js", "ts", "sh", "cmd", "bat", "json", "yaml", "yml", "toml", "xml", "xaml", "csproj", "sln"]),
        (MapFileFamily.Web, ["html", "htm", "css"]),
        (MapFileFamily.Images, ["jpg", "jpeg", "png", "gif", "webp", "heic", "heif", "avif", "svg", "bmp", "tif", "tiff"]),
        (MapFileFamily.Sounds, ["mp3", "flac", "wav", "ogg", "m4a"]),
        (MapFileFamily.Videos, ["mp4", "mkv", "mov", "avi", "webm"]));

    public static IReadOnlyList<MapFileFamily> All { get; } = Enum.GetValues<MapFileFamily>();

    public static MapFileFamily Of(string fileNameOrPath)
    {
        string extension = Path.GetExtension(fileNameOrPath);
        return extension.Length > 1 && ByExtension.TryGetValue(extension[1..], out MapFileFamily family)
            ? family
            : MapFileFamily.Other;
    }

    public static IReadOnlyList<MapFileFamily> PresentIn(IEnumerable<MapItem> items)
    {
        HashSet<MapFileFamily> present = [.. items.Select(i => i.Family)];
        return [.. All.Where(present.Contains)];
    }

    private static Dictionary<string, MapFileFamily> Build(params (MapFileFamily Family, string[] Extensions)[] table)
    {
        var map = new Dictionary<string, MapFileFamily>(StringComparer.OrdinalIgnoreCase);
        foreach ((MapFileFamily family, string[] extensions) in table)
            foreach (string extension in extensions) map.Add(extension, family);
        return map;
    }
}
