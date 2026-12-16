using System.ComponentModel;
using System.Diagnostics;

namespace Deckle.Projects;

public sealed class WindowsTerminalLauncher(IProcessStarter starter) : ITerminalLauncher
{
    public TerminalStart Launch(TerminalCommand command)
    {
        var start = new ProcessStartInfo("wt.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string argument in Arguments(command)) start.ArgumentList.Add(argument);

        try
        {
            starter.Start(start)?.Dispose();
            return new TerminalStart(true, false, TerminalStart.WindowsTerminal);
        }
        catch (Win32Exception)
        {
            return TerminalStart.Failed(TerminalStart.WindowsTerminal, "not-found");
        }
        catch (InvalidOperationException)
        {
            return TerminalStart.Failed(TerminalStart.WindowsTerminal, "start-failed");
        }
    }

    public static IReadOnlyList<string> Arguments(TerminalCommand command)
    {
        List<string> arguments =
        [
            "-w", "new",
            "--title", TitleText(command.Title),
            "--suppressApplicationTitle",
            "-d", EscapeSemicolons(command.WorkingDirectory),
        ];
        if (command.ScriptText is not null)
        {
            arguments.Add(command.Shell ?? "powershell.exe");
            arguments.Add("-NoProfile");
            arguments.Add("-ExecutionPolicy");
            arguments.Add("Bypass");
            arguments.Add("-EncodedCommand");
            arguments.Add(RunWrapper.Encode(command.ScriptText));
        }
        return arguments;
    }

    // wt.exe reads ';' as the separator of its own commands, so a ';' in a title becomes a comma.
    public static string TitleText(string title) => title.Replace(';', ',');

    private static string EscapeSemicolons(string path) => path.Replace(";", "\\;");
}
