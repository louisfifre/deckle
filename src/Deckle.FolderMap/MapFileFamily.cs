namespace Deckle.FolderMap;

// The broad families a file's extension puts it in, for the map's filter by
// type (spec, "Picturing what a folder holds" 5). The types start broad and
// grow finer: a finer type is a new member here and its extensions in
// MapFileFamilies; nothing else names the families one by one.
public enum MapFileFamily
{
    Documents,
    Code,
    Web,
    Images,
    Sounds,
    Videos,

    // Every extension the table does not name, and a file without one.
    Other,
}

// The one table of extensions by family. One family gathers the formats of one
// family: HTML and HTM both stand in Web, JPG and JPEG both in Images.
public static class MapFileFamilies
{
    private static readonly Dictionary<string, MapFileFamily> ByExtension = Build(
        (MapFileFamily.Documents, ["md", "txt", "pdf", "docx", "rtf", "odt"]),
        (MapFileFamily.Code, ["cs", "ps1", "psm1", "py", "js", "ts", "sh", "cmd", "bat", "json", "yaml", "yml", "toml", "xml", "xaml", "csproj", "sln"]),
        (MapFileFamily.Web, ["html", "htm", "css"]),
        (MapFileFamily.Images, ["jpg", "jpeg", "png", "gif", "webp", "heic", "heif", "avif", "svg", "bmp", "tif", "tiff"]),
        (MapFileFamily.Sounds, ["mp3", "flac", "wav", "ogg", "m4a"]),
        (MapFileFamily.Videos, ["mp4", "mkv", "mov", "avi", "webm"]));

    // The families in the order the filter lists them.
    public static IReadOnlyList<MapFileFamily> All { get; } = Enum.GetValues<MapFileFamily>();

    // The family of a file by its name or path, whatever the case of its extension.
    public static MapFileFamily Of(string fileNameOrPath)
    {
        string extension = Path.GetExtension(fileNameOrPath);
        return extension.Length > 1 && ByExtension.TryGetValue(extension[1..], out MapFileFamily family)
            ? family
            : MapFileFamily.Other;
    }

    // The families the items hold, in the filter's order: the filter offers
    // only these.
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
