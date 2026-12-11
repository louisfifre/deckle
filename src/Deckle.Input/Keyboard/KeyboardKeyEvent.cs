namespace Deckle.Input;

// SendInput-synthesized WM_INPUT events have hDevice == 0; RAWKEYBOARD.ExtraInformation carries the sender's dwExtraInfo.
public readonly record struct KeyboardKeyEvent(
    ushort VirtualKey,
    ushort ScanCode,
    bool IsKeyDown,
    bool IsExtended,
    bool IsInjected,
    double TimestampMs,
    uint ExtraInfo = 0);
