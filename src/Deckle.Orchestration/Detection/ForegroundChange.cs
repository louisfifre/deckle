namespace Deckle.Orchestration;

public sealed record ForegroundChange(
    nint WindowHandle,
    int ProcessId,
    string? ProcessName,
    string? ExecutablePath,
    bool IsFullscreen,
    string? MonitorDeviceName);
