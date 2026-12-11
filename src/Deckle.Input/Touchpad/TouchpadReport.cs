namespace Deckle.Input;

public sealed record TouchpadReport(
    uint ScanTime,
    int ContactCount,
    bool ButtonDown,
    TouchpadContact[] Contacts);
