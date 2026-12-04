namespace Deckle.Browser;

/// <summary>What a shortcut asks the window to do.</summary>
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

/// <summary>A key with its modifiers. <see cref="Key"/> is the name of the key as the framework names a virtual key
/// ("T", "Tab", "Left", "F5"), so the domain holds no UI type.</summary>
public readonly record struct KeyGesture(string Key, bool Ctrl = false, bool Shift = false, bool Alt = false)
{
    public override string ToString() =>
        (Ctrl ? "Ctrl+" : "") + (Shift ? "Shift+" : "") + (Alt ? "Alt+" : "") + Key;
}

// The browser's shortcuts as data: a gesture and the command it runs. Two
// commands never share a gesture (a test holds it), and one command may have
// several gestures (reload has F5 and Ctrl+R, the address field Ctrl+L, Alt+D, Ctrl+K and Ctrl+E).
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
        // Ctrl+Shift+S captures the whole page (Louis, 2026-12-04).
        (new KeyGesture("S", Ctrl: true, Shift: true), ShortcutCommand.CapturePage),
        (new KeyGesture("S", Ctrl: true), ShortcutCommand.SavePage),
        (new KeyGesture("C", Ctrl: true, Shift: true), ShortcutCommand.CopyAddress),
        (new KeyGesture("F11"), ShortcutCommand.FullScreen),
        (new KeyGesture("B", Ctrl: true), ShortcutCommand.TogglePanel),
        (new KeyGesture("J", Ctrl: true), ShortcutCommand.ShowDownloads),
        (new KeyGesture("H", Ctrl: true), ShortcutCommand.ShowHistory),
        (new KeyGesture("D", Ctrl: true), ShortcutCommand.AddBookmark),
        (new KeyGesture("O", Ctrl: true, Shift: true), ShortcutCommand.ShowBookmarks),
        // Ctrl+Q alone stays unbound: no slip of Ctrl+Q closes the browser.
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
        // Edge: F6 switches the focus to the next pane, Shift+F6 to the previous one.
        (new KeyGesture("F6"), ShortcutCommand.NextPane),
        (new KeyGesture("F6", Shift: true), ShortcutCommand.PreviousPane),
        (new KeyGesture("F9"), ShortcutCommand.ReaderView),
    ];

    /// <summary>Whether a command has a meaning in an app's window, which has
    /// one page and no panel: no tabs, no address field, no private window.</summary>
    public static bool WorksInApp(ShortcutCommand command) => command is
        ShortcutCommand.Find or ShortcutCommand.Reload or ShortcutCommand.Back or ShortcutCommand.Forward
        or ShortcutCommand.Print or ShortcutCommand.CapturePage or ShortcutCommand.SavePage or ShortcutCommand.CopyAddress or ShortcutCommand.FullScreen;

    /// <summary>The command a gesture runs, none when it is not a shortcut.</summary>
    public static ShortcutCommand? Find(KeyGesture gesture)
    {
        foreach ((KeyGesture g, ShortcutCommand command) in All)
            if (g == gesture) return command;
        return null;
    }
}

// The zoom keys are the engine's own, not the window's: Ctrl+Plus, Ctrl+Minus
// and Ctrl+0 change the page's scale by the engine's steps, as Ctrl+wheel does.
// The window keeps the engine's other shortcuts off and lets it run these
// (EngineZoomKeys in the views). Shift does not matter: Ctrl+Shift+= is Ctrl++.
public static class ZoomKeys
{
    /// <summary>The virtual-key codes, as Windows numbers them: =/+, - and 0 of the
    /// main row (VK_OEM_PLUS, VK_OEM_MINUS, '0'), then the keypad's +, - and 0.</summary>
    public static IReadOnlyList<int> VirtualKeys { get; } = [0xBB, 0xBD, 0x30, 0x6B, 0x6D, 0x60];

    /// <summary>Whether a key pressed with these modifiers is one of the zoom keys.</summary>
    public static bool IsZoomChord(int virtualKey, bool ctrl, bool alt) =>
        ctrl && !alt && VirtualKeys.Contains(virtualKey);
}

// Typing while no field of the page has the focus opens the search of the page
// with what was typed, as the spec asks. The page alone knows whether a field
// has the focus and whether it kept the key for itself (a site's own one-key
// shortcut); the window only notices a character reaching the page and asks it.
// A space, Enter, Tab or Backspace never starts a search: they scroll, follow
// or go back in the page.
public static class TypeToFind
{
    /// <summary>Whether a character typed in the page can start a search of the page.</summary>
    public static bool CanStart(char c) => !char.IsControl(c) && !char.IsWhiteSpace(c);

    /// <summary>Whether a character typed with these modifiers held is typing. Ctrl and Alt together are AltGr,
    /// which Windows sends as both (a French @, a Polish ą): typing, as with neither. One of them alone is a
    /// shortcut.</summary>
    public static bool IsTyping(bool ctrl, bool alt) => ctrl == alt;
}

// The tabs closed in this window, most recent last, so Ctrl+Shift+T opens the
// last one again. Memory only, never saved, and small.
public sealed class ClosedTabs(int capacity = 20)
{
    private readonly List<(string Url, string Title)> _stack = [];

    public int Count => _stack.Count;

    /// <summary>A blank page is not worth reopening: nothing is kept for it.</summary>
    public void Push(string url, string title)
    {
        if (url.Length == 0 || url == "about:blank") return;
        _stack.Add((url, title));
        if (_stack.Count > capacity) _stack.RemoveAt(0);
    }

    /// <summary>The last closed tab, taken off the stack; null when none.</summary>
    public (string Url, string Title)? Pop()
    {
        if (_stack.Count == 0) return null;
        (string Url, string Title) last = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        return last;
    }
}
