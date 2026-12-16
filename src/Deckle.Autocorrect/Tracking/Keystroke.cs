namespace Deckle.Autocorrect;

public enum KeystrokeKind
{
    Text,
    Backspace,
    Delete,
    Enter,
    Tab,
    Navigation,
    Escape,
    Shortcut,
    DeadKey,
    Other,
}

public readonly record struct Keystroke(KeystrokeKind Kind, string Text, double TimestampMs)
{
    public static Keystroke Of(KeystrokeKind kind, double timestampMs) =>
        new(kind, string.Empty, timestampMs);
}
