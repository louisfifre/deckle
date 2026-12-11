namespace Deckle.Projects;

public sealed class FallbackTerminalLauncher(ITerminalLauncher chosen, ITerminalLauncher fallback) : ITerminalLauncher
{
    public TerminalStart Launch(TerminalCommand command)
    {
        TerminalStart first = chosen.Launch(command);
        if (first.Started) return first;

        TerminalStart second = fallback.Launch(command);
        if (!second.Started) return second;

        DeckleProjectsSource.Log.TerminalFallbackUsed(first.Terminal, second.Terminal);
        return second with { UsedFallback = true };
    }
}

public static class TerminalLaunchers
{
    public static ITerminalLauncher Create(TerminalChoice choice, IProcessStarter? starter = null)
    {
        starter ??= new SystemProcessStarter();
        var console = new DefaultConsoleLauncher(starter);
        return choice == TerminalChoice.WindowsDefault
            ? console
            : new FallbackTerminalLauncher(new WindowsTerminalLauncher(starter), console);
    }
}
