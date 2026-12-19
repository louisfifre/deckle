using System.ComponentModel;
using System.Diagnostics;

namespace Deckle.Projects;

public sealed class DefaultConsoleLauncher(IProcessStarter starter) : ITerminalLauncher
{
    public TerminalStart Launch(TerminalCommand command)
    {
        var start = new ProcessStartInfo(command.Shell ?? "powershell.exe")
        {
            UseShellExecute = true,
            WorkingDirectory = command.WorkingDirectory,
        };
        if (command.ScriptText is not null)
            start.Arguments = $"-NoProfile -ExecutionPolicy Bypass -EncodedCommand {RunWrapper.Encode(command.ScriptText)}";

        try
        {
            starter.Start(start)?.Dispose();
            return new TerminalStart(true, false, TerminalStart.Console);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return TerminalStart.Failed(TerminalStart.Console, "start-failed");
        }
    }
}
