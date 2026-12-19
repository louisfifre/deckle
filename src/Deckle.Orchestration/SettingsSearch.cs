using Deckle.Catalog;

namespace Deckle.Orchestration;

public static class SettingsSearch
{
    public static IReadOnlyList<SettingSearchEntry> Entries { get; } =
    [
        new SettingSearchEntry
        {
            LabelKey = "OrchestrationPage_Section_Apps",
            Keywords =
            [
                "game", "steam", "application", "program", "executable", "exe",
                "hdr", "per-app", "profile",
            ],
        },
        new SettingSearchEntry
        {
            LabelKey = "OrchestrationPage_Section_Scan",
            Keywords = ["steam", "library", "find", "discover", "import", "games", "apps"],
        },
        new SettingSearchEntry
        {
            LabelKey = "OrchestrationPage_FoldersExpander",
            Keywords = ["steam", "scan", "library", "folder"],
        },
    ];
}
