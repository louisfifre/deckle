using System.Collections.Frozen;

namespace Deckle.FolderMap;

internal readonly record struct MapReading(MapLoading Loading, MapReaders AtStartBy)
{
    public static MapReading NotLoaded => new(MapLoading.NotLoaded, MapReaders.None);

    public static MapReading OnDemand => new(MapLoading.OnDemand, MapReaders.None);

    public static MapReading AtStart(MapReaders readers) =>
        readers == MapReaders.None ? NotLoaded : new(MapLoading.AtSessionStart, readers);
}

internal sealed record FileConvention(
    MapItemKind Kind,
    Func<MapFileFacts, bool> Matches,
    Func<MapFileFacts, MapReading> Reading,
    string Source,
    bool ExpandsImports = false);

internal sealed record McpConfigConvention(string RelativePath, string ServersKey, string Source);

internal static class MapConventions
{
    internal const string ClaudeMemory = "https://code.claude.com/docs/en/memory";
    internal const string ClaudeSkills = "https://code.claude.com/docs/en/skills";
    internal const string ClaudeSubagents = "https://code.claude.com/docs/en/sub-agents";
    internal const string ClaudeMcp = "https://code.claude.com/docs/en/mcp";
    internal const string AgentsMd = "https://agents.md";
    internal const string CodexAgentsMd = "https://learn.chatgpt.com/docs/agent-configuration/agents-md";
    internal const string CodexSkills = "https://learn.chatgpt.com/docs/build-skills";
    internal const string CopilotInstructions = "https://docs.github.com/en/copilot/how-tos/configure-custom-instructions/add-repository-instructions";
    internal const string GeminiContext = "https://google-gemini.github.io/gemini-cli/docs/cli/gemini-md.html";
    internal const string GeminiMcp = "https://google-gemini.github.io/gemini-cli/docs/tools/mcp-server.html";
    internal const string CursorRules = "https://cursor.com/docs/context/rules";
    internal const string CursorMcp = "https://cursor.com/docs/context/mcp";
    internal const string VsCodeMcp = "https://code.visualstudio.com/docs/copilot/customization/mcp-servers";
    internal const string GitHubHealthFiles = "https://docs.github.com/en/communities/setting-up-your-project-for-healthy-contributions/creating-a-default-community-health-file";
    internal const string GitHubReadme = "https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/about-readmes";
    internal const string ScriptsByExtension = "Windows runs .cmd and .bat (PATHEXT), PowerShell .ps1, a Unix shell .sh; a Python or JavaScript file counts only when written to be run (a #! line, or Python's __main__ guard)";

    internal const int MaxImportHops = 4;

    internal const MapReaders ImportExpanding = MapReaders.ClaudeCode | MapReaders.GeminiCli;

    private static readonly string[] ClaudeMdAtRoot = ["CLAUDE.md", ".claude/CLAUDE.md", "CLAUDE.local.md"];

    private static bool HasClaudeMdAtRoot(MapFileFacts f) => ClaudeMdAtRoot.Any(f.Exists);

    private static readonly FrozenSet<string> StandardStems = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        "CONTRIBUTING", "CODE_OF_CONDUCT", "SECURITY", "SUPPORT", "ACCESSIBILITY", "FUNDING",
        "LICENSE", "LICENCE", "COPYING", "CHANGELOG", "CODEOWNERS", "CITATION");

    private static readonly string[] StandardFolders = ["", ".github", "docs"];

    private static readonly FrozenSet<string> RunExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".ps1", ".cmd", ".bat", ".sh", ".bash", ".zsh");

    private static readonly FrozenSet<string> RunWhenWrittenToRunExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".py", ".js", ".mjs", ".cjs", ".ts");

    internal static readonly IReadOnlyList<FileConvention> Files =
    [
        new(MapItemKind.ContextFile, f => ClaudeMdAtRoot.Any(f.Is),
            _ => MapReading.AtStart(MapReaders.ClaudeCode), ClaudeMemory, ExpandsImports: true),

        new(MapItemKind.ContextFile, f => f.Named("CLAUDE.md") || f.Named("CLAUDE.local.md"),
            _ => MapReading.OnDemand, ClaudeMemory, ExpandsImports: true),

        new(MapItemKind.ContextFile, f => f.Under(".claude/rules") && f.Extension == ".md",
            f => f.FrontMatter.Has("paths") ? MapReading.OnDemand : MapReading.AtStart(MapReaders.ClaudeCode),
            ClaudeMemory, ExpandsImports: true),
        new(MapItemKind.ContextFile, f => f.UnderAny(".claude/rules") && f.Extension == ".md",
            _ => MapReading.OnDemand, ClaudeMemory, ExpandsImports: true),

        new(MapItemKind.ContextFile, f => f.Is("AGENTS.md"),
            f => MapReading.AtStart(
                (f.Exists("AGENTS.override.md") ? MapReaders.None : MapReaders.Codex)
                | MapReaders.GitHubCopilot | MapReaders.Cursor
                | (HasClaudeMdAtRoot(f) ? MapReaders.None : MapReaders.ClaudeCode)),
            CodexAgentsMd + " ; " + ClaudeMemory + " ; " + CopilotInstructions + " ; " + CursorRules, ExpandsImports: true),
        new(MapItemKind.ContextFile, f => f.Is(".claude/AGENTS.md"),
            f => MapReading.AtStart(HasClaudeMdAtRoot(f) ? MapReaders.None : MapReaders.ClaudeCode),
            ClaudeMemory, ExpandsImports: true),
        new(MapItemKind.ContextFile, f => f.Is("AGENTS.override.md"),
            _ => MapReading.AtStart(MapReaders.Codex), CodexAgentsMd),
        new(MapItemKind.ContextFile, f => f.Named("AGENTS.md") || f.Named("AGENTS.override.md"),
            _ => MapReading.OnDemand, CodexAgentsMd + " ; " + AgentsMd, ExpandsImports: true),

        new(MapItemKind.ContextFile, f => f.Named("GEMINI.md"),
            _ => MapReading.AtStart(MapReaders.GeminiCli), GeminiContext, ExpandsImports: true),

        new(MapItemKind.ContextFile, f => f.Is(".github/copilot-instructions.md"),
            _ => MapReading.AtStart(MapReaders.GitHubCopilot), CopilotInstructions),
        new(MapItemKind.ContextFile,
            f => f.Under(".github/instructions") && f.FileName.EndsWith(".instructions.md", StringComparison.OrdinalIgnoreCase),
            f => f.FrontMatter["applyTo"] is "**" or "**/*" ? MapReading.AtStart(MapReaders.GitHubCopilot) : MapReading.OnDemand,
            CopilotInstructions),

        new(MapItemKind.ContextFile, f => f.Under(".cursor/rules") && f.Extension == ".mdc",
            f => string.Equals(f.FrontMatter["alwaysApply"], "true", StringComparison.OrdinalIgnoreCase)
                ? MapReading.AtStart(MapReaders.Cursor) : MapReading.OnDemand,
            CursorRules),

        new(MapItemKind.ContextFile, f => f.Under(".claude/agents") && f.Extension == ".md",
            _ => MapReading.OnDemand, ClaudeSubagents),

        new(MapItemKind.Skill, f => f.Named("SKILL.md"),
            _ => MapReading.OnDemand, ClaudeSkills + " ; " + CodexSkills),

        new(MapItemKind.Skill, f => f.Under(".claude/commands") && f.Extension == ".md",
            _ => MapReading.OnDemand, ClaudeSkills),

        new(MapItemKind.StandardFile, f => string.Equals(f.Stem, "README", StringComparison.OrdinalIgnoreCase),
            _ => MapReading.NotLoaded, GitHubReadme),
        new(MapItemKind.StandardFile,
            f => StandardStems.Contains(f.Stem) && StandardFolders.Any(d => string.Equals(d, f.Folder, StringComparison.OrdinalIgnoreCase)),
            _ => MapReading.NotLoaded, GitHubHealthFiles),

        new(MapItemKind.Script, f => RunExtensions.Contains(f.Extension),
            _ => MapReading.NotLoaded, ScriptsByExtension),
        new(MapItemKind.Script, f => RunWhenWrittenToRunExtensions.Contains(f.Extension) && IsWrittenToRun(f),
            _ => MapReading.NotLoaded, ScriptsByExtension),
    ];

    internal static readonly IReadOnlyList<McpConfigConvention> McpConfigs =
    [
        new(".mcp.json", "mcpServers", ClaudeMcp),
        new(".vscode/mcp.json", "servers", VsCodeMcp),
        new(".cursor/mcp.json", "mcpServers", CursorMcp),
        new(".gemini/settings.json", "mcpServers", GeminiMcp),
    ];

    internal static readonly FrozenDictionary<string, MapSkipReason> SkippedFolders =
        new Dictionary<string, MapSkipReason>(StringComparer.OrdinalIgnoreCase)
        {
            [".git"] = MapSkipReason.VersionControl,
            [".hg"] = MapSkipReason.VersionControl,
            [".svn"] = MapSkipReason.VersionControl,
            ["node_modules"] = MapSkipReason.Dependencies,
            [".venv"] = MapSkipReason.Dependencies,
            ["venv"] = MapSkipReason.Dependencies,
            ["__pypackages__"] = MapSkipReason.Dependencies,
            ["bin"] = MapSkipReason.BuildOutput,
            ["obj"] = MapSkipReason.BuildOutput,
            ["artifacts"] = MapSkipReason.BuildOutput,
            ["dist"] = MapSkipReason.BuildOutput,
            ["out"] = MapSkipReason.BuildOutput,
            ["target"] = MapSkipReason.BuildOutput,
            ["TestResults"] = MapSkipReason.BuildOutput,
            ["__pycache__"] = MapSkipReason.BuildOutput,
            [".vs"] = MapSkipReason.BuildOutput,
            [".next"] = MapSkipReason.BuildOutput,
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    internal static FileConvention? Recognise(MapFileFacts facts) => Files.FirstOrDefault(rule => rule.Matches(facts));

    private static bool IsWrittenToRun(MapFileFacts f)
    {
        string? text = f.Text;
        if (text is null) return false;
        if (text.StartsWith("#!", StringComparison.Ordinal)) return true;
        return f.Extension == ".py" && text.Contains("__name__", StringComparison.Ordinal) && text.Contains("__main__", StringComparison.Ordinal);
    }
}
