namespace Deckle.Orchestration;

public sealed record ProcessStarted(int ProcessId, string ProcessName, string? ExecutablePath);
