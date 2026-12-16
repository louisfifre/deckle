using System.Diagnostics;

namespace Deckle.Projects;

public interface ITerminalLauncher
{
    TerminalStart Launch(TerminalCommand command);
}

public interface IProcessStarter
{
    Process? Start(ProcessStartInfo info);
}

public sealed class SystemProcessStarter : IProcessStarter
{
    public Process? Start(ProcessStartInfo info) => Process.Start(info);
}
