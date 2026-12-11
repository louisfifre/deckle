using Deckle.FolderMap;

namespace Deckle.Folders.Views;

internal static class MapKindText
{
    public static string Name(MapItemKind kind) => FoldersText.Get($"Map_Kind_{kind}");

    public static string Plural(MapItemKind kind) => FoldersText.Get($"Map_Kinds_{kind}");

    public static string LookedFor() =>
        FoldersText.Format("Map_LookedFor_Format", string.Join(
            FoldersText.Get("Map_LookedFor_Separator"),
            MapInventory.KindsLookedFor.Select(k => FoldersText.Get($"Map_LookedFor_{k}"))));

    public static string Glyph(MapItemKind kind) => kind switch
    {
        MapItemKind.ContextFile => "",
        MapItemKind.Skill => "",
        MapItemKind.McpServer => "",
        MapItemKind.Script => "",
        _ => "",
    };

    public static string LoadingTip(MapLoading loading) => FoldersText.Get($"Map_Loading_{loading}_Tip");

    public static string Loading(MapLoading loading) => FoldersText.Get($"Map_Loading_{loading}");

    public static string? Readers(MapReaders readers)
    {
        if (readers == MapReaders.None) return null;
        var names = new List<string>();
        if (readers.HasFlag(MapReaders.ClaudeCode)) names.Add("Claude Code");
        if (readers.HasFlag(MapReaders.Codex)) names.Add("Codex");
        if (readers.HasFlag(MapReaders.GitHubCopilot)) names.Add("GitHub Copilot");
        if (readers.HasFlag(MapReaders.GeminiCli)) names.Add("Gemini CLI");
        if (readers.HasFlag(MapReaders.Cursor)) names.Add("Cursor");
        return string.Join(", ", names);
    }

    public static string Place(MapItem item) =>
        item.Kind == MapItemKind.Skill && item.RelativePath.EndsWith("/SKILL.md", StringComparison.OrdinalIgnoreCase)
            ? item.RelativePath[..^"/SKILL.md".Length]
            : item.RelativePath;

    public static string Count(int value) => value.ToString("N0", FoldersText.Culture);
}
