namespace Deckle.Projects;

public sealed record TerminalCommand(
    string WorkingDirectory,
    string Title,
    string? Shell = null,
    string? ScriptText = null);

public sealed record TerminalStart(bool Started, bool UsedFallback, string Terminal, string? FailureReason = null)
{
    public const string WindowsTerminal = "windows-terminal";
    public const string Console = "console";

    public static TerminalStart Failed(string terminal, string reason) => new(false, false, terminal, reason);
}
