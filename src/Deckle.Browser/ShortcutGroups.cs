namespace Deckle.Browser;

public enum ShortcutGroup { TabsAndSites, Page, Window }

public sealed record ShortcutRow(string Action, IReadOnlyList<ShortcutCommand> Commands, IReadOnlyList<IReadOnlyList<string>> Chords);

public static class ShortcutGroups
{
    private static readonly (ShortcutGroup Group, string Action, ShortcutCommand[] Commands)[] Plan =
    [
        (ShortcutGroup.TabsAndSites, "NewTab", [ShortcutCommand.NewTab]),
        (ShortcutGroup.TabsAndSites, "CloseTab", [ShortcutCommand.CloseTab]),
        (ShortcutGroup.TabsAndSites, "ReopenClosedTab", [ShortcutCommand.ReopenClosedTab]),
        (ShortcutGroup.TabsAndSites, "ShowItems",
            [ShortcutCommand.ShowItem1, ShortcutCommand.ShowItem2, ShortcutCommand.ShowItem3, ShortcutCommand.ShowItem4, ShortcutCommand.ShowItem5,
             ShortcutCommand.ShowItem6, ShortcutCommand.ShowItem7, ShortcutCommand.ShowItem8, ShortcutCommand.ShowItem9]),
        (ShortcutGroup.TabsAndSites, "NextTab", [ShortcutCommand.NextTab]),
        (ShortcutGroup.TabsAndSites, "PreviousTab", [ShortcutCommand.PreviousTab]),
        (ShortcutGroup.TabsAndSites, "MoveTabUp", [ShortcutCommand.MoveTabUp]),
        (ShortcutGroup.TabsAndSites, "MoveTabDown", [ShortcutCommand.MoveTabDown]),

        (ShortcutGroup.Page, "Back", [ShortcutCommand.Back]),
        (ShortcutGroup.Page, "Forward", [ShortcutCommand.Forward]),
        (ShortcutGroup.Page, "Reload", [ShortcutCommand.Reload]),
        (ShortcutGroup.Page, "Find", [ShortcutCommand.Find]),
        (ShortcutGroup.Page, "ZoomIn", []),
        (ShortcutGroup.Page, "ZoomOut", []),
        (ShortcutGroup.Page, "ZoomReset", []),
        (ShortcutGroup.Page, "Print", [ShortcutCommand.Print]),
        (ShortcutGroup.Page, "SavePage", [ShortcutCommand.SavePage]),
        (ShortcutGroup.Page, "CapturePage", [ShortcutCommand.CapturePage]),
        (ShortcutGroup.Page, "ReaderView", [ShortcutCommand.ReaderView]),
        (ShortcutGroup.Page, "CopyAddress", [ShortcutCommand.CopyAddress]),
        (ShortcutGroup.Page, "FullScreen", [ShortcutCommand.FullScreen]),
        (ShortcutGroup.Page, "ShowHistory", [ShortcutCommand.ShowHistory]),
        (ShortcutGroup.Page, "AddBookmark", [ShortcutCommand.AddBookmark]),
        (ShortcutGroup.Page, "ShowBookmarks", [ShortcutCommand.ShowBookmarks]),
        (ShortcutGroup.Page, "ShowDownloads", [ShortcutCommand.ShowDownloads]),

        (ShortcutGroup.Window, "FocusAddress", [ShortcutCommand.FocusAddress]),
        (ShortcutGroup.Window, "TogglePanel", [ShortcutCommand.TogglePanel]),
        (ShortcutGroup.Window, "NextPane", [ShortcutCommand.NextPane]),
        (ShortcutGroup.Window, "PreviousPane", [ShortcutCommand.PreviousPane]),
        (ShortcutGroup.Window, "PrivateWindow", [ShortcutCommand.PrivateWindow]),
        (ShortcutGroup.Window, "Quit", [ShortcutCommand.Quit]),
    ];

    private static readonly Dictionary<string, string> ZoomKeyLabels = new()
    {
        ["ZoomIn"] = "+",
        ["ZoomOut"] = "-",
        ["ZoomReset"] = "0",
    };

    public static IReadOnlyList<(ShortcutGroup Group, IReadOnlyList<ShortcutRow> Rows)> Build() => Build(Shortcuts.All);

    public static IReadOnlyList<(ShortcutGroup Group, IReadOnlyList<ShortcutRow> Rows)> Build(
        IReadOnlyList<(KeyGesture Gesture, ShortcutCommand Command)> table)
    {
        List<(ShortcutGroup, IReadOnlyList<ShortcutRow>)> groups = [];
        foreach (ShortcutGroup group in Enum.GetValues<ShortcutGroup>())
        {
            List<ShortcutRow> rows = [];
            foreach ((ShortcutGroup g, string action, ShortcutCommand[] commands) in Plan)
            {
                if (g != group) continue;
                if (ZoomKeyLabels.TryGetValue(action, out string? label))
                {
                    rows.Add(new ShortcutRow(action, [], [["Ctrl", label]]));
                    continue;
                }
                IReadOnlyList<IReadOnlyList<string>> chords = action == "ShowItems"
                    ? (table.Any(t => commands.Contains(t.Command)) ? [["Ctrl", "1–9"]] : [])
                    : [.. table.Where(t => commands.Contains(t.Command)).Select(t => Parts(t.Gesture))];
                if (chords.Count > 0) rows.Add(new ShortcutRow(action, commands, chords));
            }
            groups.Add((group, rows));
        }
        return groups;
    }

    public static IReadOnlyList<string> Parts(KeyGesture gesture)
    {
        List<string> parts = [];
        if (gesture.Ctrl) parts.Add("Ctrl");
        if (gesture.Shift) parts.Add("Shift");
        if (gesture.Alt) parts.Add("Alt");
        parts.Add(KeyLabel(gesture.Key));
        return parts;
    }

    private static string KeyLabel(string key) => key switch
    {
        "PageUp" => "Page up",
        "PageDown" => "Page down",
        _ when key.StartsWith("Number", StringComparison.Ordinal) && key.Length == 7 && char.IsDigit(key[6]) => key[6].ToString(),
        _ => key,
    };
}
