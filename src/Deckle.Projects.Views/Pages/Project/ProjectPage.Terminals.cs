using Deckle.Diagnostics;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private static readonly TimeSpan TerminalRecheck = TimeSpan.FromSeconds(4);

    private IReadOnlySet<ActionRef> _openTerminals = new HashSet<ActionRef>();
    private DateTimeOffset _terminalsTaken = DateTimeOffset.MinValue;
    private bool _terminalsBusy;
    private bool _terminalsAgain;

    private bool TerminalIsOpen(ActionRef action) => _openTerminals.Contains(action);

    private void RecheckTerminalsIfStale()
    {
        if (_openTerminals.Count == 0) return;
        if (_context.Workspace.Clock.GetUtcNow() - _terminalsTaken < TerminalRecheck) return;
        RefreshTerminals();
    }

    private void RefreshTerminals()
    {
        if (_disposed || Project is not { } project) return;
        if (_terminalsBusy)
        {
            _terminalsAgain = true;
            return;
        }

        ActionRef[] actions = [.. project.Pinned.Select(p => p.Action)];
        ProjectsContext context = _context;
        string projectId = _projectId;
        _terminalsBusy = true;

        _ = Task.Run(() =>
        {
            try
            {
                IReadOnlySet<ActionRef> open = context.Workspace.Runner.ActionsWithOpenTerminal(projectId, actions);
                DateTimeOffset taken = context.Workspace.Clock.GetUtcNow();
                context.Dispatch(() =>
                {
                    if (!Finish()) return;
                    _terminalsTaken = taken;
                    if (_openTerminals.SetEquals(open)) return;
                    _openTerminals = open;
                    ApplyActions();
                });
            }
            catch (Exception ex)
            {
                DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
                context.Dispatch(() => Finish());
            }
        });
    }

    private bool Finish()
    {
        _terminalsBusy = false;
        if (_disposed) return false;
        if (_terminalsAgain)
        {
            _terminalsAgain = false;
            RefreshTerminals();
        }
        return true;
    }
}
