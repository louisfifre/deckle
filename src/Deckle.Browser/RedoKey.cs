namespace Deckle.Browser;

/// <summary>The one key that redoes in the browser: Ctrl+Shift+Z (spec rule 10). Ctrl+Y is not a redo here, in a page's
/// field or in the browser's own.</summary>
public static class RedoKey
{
    /// <summary>Whether the key with its modifiers is the redo the browser accepts: Ctrl+Shift+Z, with no Alt.</summary>
    public static bool IsAccepted(KeyGesture gesture) =>
        gesture is { Ctrl: true, Shift: true, Alt: false } && IsKey(gesture, "Z");

    /// <summary>Whether the key with its modifiers is the Ctrl+Y of other editors (no Shift, no Alt), which the browser
    /// does not take for a redo.</summary>
    public static bool IsRefused(KeyGesture gesture) =>
        gesture is { Ctrl: true, Shift: false, Alt: false } && IsKey(gesture, "Y");

    private static bool IsKey(KeyGesture gesture, string name) =>
        string.Equals(gesture.Key, name, StringComparison.OrdinalIgnoreCase);
}
