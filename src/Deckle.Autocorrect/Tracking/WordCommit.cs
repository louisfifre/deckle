namespace Deckle.Autocorrect;

public sealed record WordCommit(
    string Word, char Boundary, string? PreviousWord, string? PreviousPreviousWord, double TimestampMs,
    bool Reopened = false, string PrecedingSeparators = "");

public sealed record WordEdit(string Original, string Replacement, double TimestampMs);

public enum ResetReason
{
    FocusChanged,
    PointerInteraction,
    Navigation,
    Escape,
    Shortcut,
    Enter,
    Delete,
    DeadKey,
    BufferLimit,
    PasswordSurface,
    ExternalMutation,
}
