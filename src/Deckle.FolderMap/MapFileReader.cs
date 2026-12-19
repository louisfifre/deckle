using System.Text;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.FolderMap;

public sealed record MapCitation(string RelativePath, string Path, string Name);

public static class MapFileReader
{
    public const int HeaderBytes = 64 * 1024;

    public static MapHeader? ReadHeader(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            byte[] buffer = new byte[HeaderBytes];
            int count = 0;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int read;
                while (count < buffer.Length && (read = stream.Read(buffer, count, buffer.Length - count)) > 0) count += read;
            }
            int skip = count >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF ? 3 : 0;
            return MapHeaderReader.Read(Encoding.UTF8.GetString(buffer, skip, count - skip), extension);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFolderMapSource.Log.MapFileUnreadable(extension, ExceptionTypeName.Of(ex));
            return null;
        }
    }

    public static bool ListsLinks(string path, string folder) => Recognise(path, folder) is not null;

    public static IReadOnlyList<MapCitation> ReadCites(string path, string folder)
    {
        string root = RootOf(folder);
        if (Recognise(path, folder) is not { } found) return [];
        (FileConvention rule, MapFileFacts facts) = found;
        if (facts.Text is not { } text)
        {
            if (facts.Unreadable) DeckleFolderMapSource.Log.MapFileUnreadable(facts.Extension, "Unreadable");
            return [];
        }

        var cited = new Dictionary<string, MapCitation>(StringComparer.OrdinalIgnoreCase);
        foreach (MapHit hit in MapLinkReader.Read(text, rule.Kind == MapItemKind.Script, rule.ExpandsImports))
        {
            foreach (string raw in Candidates(hit))
            {
                foreach (string basis in hit.Kind is MapHitKind.ScriptPath or MapHitKind.Name ? (string[])[facts.Folder, ""] : [facts.Folder])
                {
                    if (MapPaths.Resolve(root, basis, raw) is not { } target
                        || string.Equals(target, facts.RelativePath, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Describe(root, target) is not { } citation) continue;
                    cited.TryAdd(citation.RelativePath, citation);
                    break;
                }
            }
        }
        return [.. cited.Values
            .OrderBy(c => c.Name, FolderNameOrder.Comparer)
            .ThenBy(c => c.RelativePath, StringComparer.Ordinal)];
    }

    private static IEnumerable<string> Candidates(MapHit hit)
    {
        switch (hit.Kind)
        {
            case MapHitKind.Link:
                if (MapLinkReader.LinkPath(hit.Value) is { } linked) yield return linked;
                break;
            case MapHitKind.Import:
                if (!hit.Value.StartsWith('~')) yield return hit.Value;
                break;
            case MapHitKind.ScriptPath:
                yield return hit.Value;
                break;
            case MapHitKind.Name:
                if (hit.Value.Contains('/')) yield return hit.Value;
                break;
        }
    }

    private static MapCitation? Describe(string root, string relative)
    {
        string full = Path.Combine(root, relative);
        if (Directory.Exists(full))
        {
            relative += "/SKILL.md";
            full = Path.Combine(root, relative);
        }
        if (!File.Exists(full)) return null;
        MapFileFacts facts = Facts(root, full);
        return MapConventions.Recognise(facts) is { } rule
            ? new MapCitation(facts.RelativePath, full, MapInventoryBuilder.NameOf(rule.Kind, facts))
            : null;
    }

    private static (FileConvention Rule, MapFileFacts Facts)? Recognise(string path, string folder)
    {
        string root = RootOf(folder);
        string full = Path.GetFullPath(path);
        string relative = MapPaths.Relative(root, full);
        if (relative.Length == 0 || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative)) return null;
        MapFileFacts facts = Facts(root, full);
        return MapConventions.Recognise(facts) is { } rule ? (rule, facts) : null;
    }

    private static string RootOf(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private static MapFileFacts Facts(string root, string full) =>
        new(full, MapPaths.Relative(root, full), relative => File.Exists(Path.Combine(root, relative)), MapLimits.Default.MaxFileBytes);
}
