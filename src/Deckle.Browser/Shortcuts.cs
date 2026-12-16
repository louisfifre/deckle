namespace Deckle.Browser;

public enum ShortcutCommand
{
    NewTab,
    CloseTab,
    ReopenClosedTab,
    FocusAddress,
    Find,
    Reload,
    Back,
    Forward,
    NextTab,
    PreviousTab,
    PrivateWindow,
    Print,
    CapturePage,
    SavePage,
    CopyAddress,
    FullScreen,
    TogglePanel,
    ShowDownloads,
    ShowHistory,
    AddBookmark,
    ShowBookmarks,
    Quit,
    ShowItem1,
    ShowItem2,
    ShowItem3,
    ShowItem4,
    ShowItem5,
    ShowItem6,
    ShowItem7,
    ShowItem8,
    ShowItem9,
    MoveTabUp,
    MoveTabDown,
    NextPane,
    PreviousPane,
    ReaderView,
}

public readonly record struct KeyGesture(string Key, bool Ctrl = false, bool Shift = false, bool Alt = false)
{
    public override string ToString() =>
        (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "") + Key;
}

public static class Shortcuts
{
    public static IReadOnlyList<(KeyGesture Gesture, ShortcutCommand Command)> All { get; } =
    [
        (new KeyGesture("T", Ctrl: true), ShortcutCommand.NewTab),
        (new KeyGesture("W", Ctrl: true), ShortcutCommand.CloseTab),
        (new KeyGesture("T", Ctrl: true, Shift: true), ShortcutCommand.ReopenClosedTab),
        (new KeyGesture("L", Ctrl: true), ShortcutCommand.FocusAddress),
        (new KeyGesture("D", Alt: true), ShortcutCommand.FocusAddress),
        (new KeyGesture("K", Ctrl: true), ShortcutCommand.FocusAddress),
        (new KeyGesture("E", Ctrl: true), ShortcutCommand.FocusAddress),
        (new KeyGesture("F", Ctrl: true), ShortcutCommand.Find),
        (new KeyGesture("F5"), ShortcutCommand.Reload),
        (new KeyGesture("R", Ctrl: true), ShortcutCommand.Reload),
        (new KeyGesture("Left", Alt: true), ShortcutCommand.Back),
        (new KeyGesture("Right", Alt: true), ShortcutCommand.Forward),
        (new KeyGesture("Tab", Ctrl: true), ShortcutCommand.NextTab),
        (new KeyGesture("Tab", Ctrl: true, Shift: true), ShortcutCommand.PreviousTab),
        (new KeyGesture("N", Ctrl: true, Shift: true), ShortcutCommand.PrivateWindow),
        (new KeyGesture("P", Ctrl: true), ShortcutCommand.Print),
        (new KeyGesture("S", Ctrl: true, Shift: true), ShortcutCommand.CapturePage),
        (new KeyGesture("S", Ctrl: true), ShortcutCommand.SavePage),
        (new KeyGesture("C", Ctrl: true, Shift: true), ShortcutCommand.CopyAddress),
        (new KeyGesture("F11"), ShortcutCommand.FullScreen),
        (new KeyGesture("B", Ctrl: true), ShortcutCommand.TogglePanel),
        (new KeyGesture("J", Ctrl: true), ShortcutCommand.ShowDownloads),
        (new KeyGesture("H", Ctrl: true), ShortcutCommand.ShowHistory),
        (new KeyGesture("D", Ctrl: true), ShortcutCommand.AddBookmark),
        (new KeyGesture("O", Ctrl: true, Shift: true), ShortcutCommand.ShowBookmarks),
        (new KeyGesture("Q", Ctrl: true, Shift: true), ShortcutCommand.Quit),
        (new KeyGesture("Number1", Ctrl: true), ShortcutCommand.ShowItem1),
        (new KeyGesture("Number2", Ctrl: true), ShortcutCommand.ShowItem2),
        (new KeyGesture("Number3", Ctrl: true), ShortcutCommand.ShowItem3),
        (new KeyGesture("Number4", Ctrl: true), ShortcutCommand.ShowItem4),
        (new KeyGesture("Number5", Ctrl: true), ShortcutCommand.ShowItem5),
        (new KeyGesture("Number6", Ctrl: true), ShortcutCommand.ShowItem6),
        (new KeyGesture("Number7", Ctrl: true), ShortcutCommand.ShowItem7),
        (new KeyGesture("Number8", Ctrl: true), ShortcutCommand.ShowItem8),
        (new KeyGesture("Number9", Ctrl: true), ShortcutCommand.ShowItem9),
        (new KeyGesture("PageUp", Ctrl: true, Shift: true), ShortcutCommand.MoveTabUp),
        (new KeyGesture("PageDown", Ctrl: true, Shift: true), ShortcutCommand.MoveTabDown),
        (new KeyGesture("F6"), ShortcutCommand.NextPane),
        (new KeyGesture("F6", Shift: true), ShortcutCommand.PreviousPane),
        (new KeyGesture("F9"), ShortcutCommand.ReaderView),
    ];

    public static bool WorksInApp(ShortcutCommand command) => command is
        ShortcutCommand.Find or ShortcutCommand.Reload or ShortcutCommand.Back or ShortcutCommand.Forward
        or ShortcutCommand.Print or ShortcutCommand.CapturePage or ShortcutCommand.SavePage or ShortcutCommand.CopyAddress or ShortcutCommand.FullScreen;

    public static ShortcutCommand? Find(KeyGesture gesture)
    {
        foreach ((KeyGesture g, ShortcutCommand command) in All)
            if (g == gesture) return command;
        return null;
    }
}

public static class ZoomKeys
{
    public static IReadOnlyList<int> VirtualKeys { get; } = [0xBB, 0xBD, 0x30, 0x6B, 0x6D, 0x60];

    public static bool IsZoomChord(int virtualKey, bool ctrl, bool alt) =>
        ctrl && !alt && VirtualKeys.Contains(virtualKey);
}

public static class TypeToFind
{
    public static bool CanStart(char c) => !char.IsControl(c) && !char.IsWhiteSpace(c);

    public static bool IsTyping(bool ctrl, bool alt) => ctrl == alt;
}

public sealed class ClosedTabs(int capacity = 20)
{
    private readonly List<(string Url, string Title)> _stack = [];

    public int Count => _stack.Count;

    public void Push(string url, string title)
    {
        if (url.Length == 0 || url == "about:blank") return;
        _stack.Add((url, title));
        if (_stack.Count > capacity) _stack.RemoveAt(0);
    }

    public (string Url, string Title)? Pop()
    {
        if (_stack.Count == 0) return null;
        (string Url, string Title) last = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return last;
    }
}
