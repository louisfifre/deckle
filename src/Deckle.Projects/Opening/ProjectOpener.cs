using System.ComponentModel;
using System.Diagnostics;

namespace Deckle.Projects;

public sealed class ProjectOpener(ITerminalLauncher terminal, string? shell, IProcessStarter? starter = null) : IProjectOpener
{
    private readonly IProcessStarter _starter = starter ?? new SystemProcessStarter();

    public bool OpenInExplorer(string projectPath)
    {
        if (!Directory.Exists(projectPath)) return Failed("explorer", "folder-missing");
        return Shell("explorer", new ProcessStartInfo(projectPath) { UseShellExecute = true });
    }

    public bool OpenInTerminal(string projectPath)
    {
        if (!Directory.Exists(projectPath)) return Failed("terminal", "folder-missing");
        return Terminal("terminal", new TerminalCommand(projectPath, Title: "Terminal", shell, ScriptText: null));
    }

    public bool OpenScriptMenu(string projectPath)
    {
        string menu = Path.Combine(projectPath, "scripts", "menu.ps1");
        if (!Directory.Exists(projectPath)) return Failed("script-menu", "folder-missing");
        if (!File.Exists(menu)) return Failed("script-menu", "no-menu");
        if (shell is null) return Failed("script-menu", "no-shell");
        return Terminal("script-menu", new TerminalCommand(projectPath, Title: "Script menu", shell, RunWrapper.BuildMenu(shell, menu)));
    }

    public bool OpenWebPage(Uri page)
    {
        if (page.Scheme != Uri.UriSchemeHttps) return Failed("web-page", "not-https");
        return Shell("web-page", new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }

    private bool Shell(string kind, ProcessStartInfo start)
    {
        try
        {
            _starter.Start(start)?.Dispose();
            DeckleProjectsSource.Log.ProjectLinkOpened(kind);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return Failed(kind, "shell-error");
        }
    }

    private bool Terminal(string kind, TerminalCommand command)
    {
        TerminalStart start = terminal.Launch(command);
        if (!start.Started) return Failed(kind, start.FailureReason ?? "terminal-unavailable");
        DeckleProjectsSource.Log.ProjectLinkOpened(kind);
        return true;
    }

    private static bool Failed(string kind, string reason)
    {
        DeckleProjectsSource.Log.ProjectLinkFailed(kind, reason);
        return false;
    }
}
