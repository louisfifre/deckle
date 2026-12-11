namespace Deckle.Browser;

public static class RedoKey
{
    public static bool IsAccepted(KeyGesture gesture) =>
        gesture is { Ctrl: true, Shift: true, Alt: false } && IsKey(gesture, "Z");

    public static bool IsRefused(KeyGesture gesture) =>
        gesture is { Ctrl: true, Shift: false, Alt: false } && IsKey(gesture, "Y");

    private static bool IsKey(KeyGesture gesture, string name) =>
        string.Equals(gesture.Key, name, StringComparison.OrdinalIgnoreCase);
}
