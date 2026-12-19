using Deckle.Diagnostics;
using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private void ConfigureActions()
    {
        Pinned.RunRequested += action =>
            _ = StartAsync(() => _context.Workspace.StartPinnedActionAsync(_projectId, action));
        Pinned.ShowTerminalRequested += ShowTerminal;
        Pinned.PinRequested += ShowPinFlyout;
    }

    private bool HasScriptMenu(ProjectEntry project) =>
        _context.Workspace.Readings.Get(project.Id)?.HasScriptMenu ?? _probe?.HasMenu ?? false;

    private bool CanStartAnAction(ProjectEntry project, bool missing) =>
        !missing && _context.Workspace.Shell is not null && HasScriptMenu(project);

    private void ApplyPinned(ProjectEntry project)
    {
        bool missing = FolderIsMissing(project);
        PinnedMenuKind kind = MenuKindOf(project);

        bool awaitingMenu = kind == PinnedMenuKind.Listed && _listing is null;
        Pinned.Visibility = awaitingMenu ? Visibility.Collapsed : Visibility.Visible;
        if (awaitingMenu) return;

        bool canStart = CanStartAnAction(project, missing) && kind is PinnedMenuKind.Listed or PinnedMenuKind.Unreadable;
        DateTimeOffset now = _context.Workspace.Clock.GetUtcNow();
        ActionRunBoard board = _context.Workspace.Board;
        ActionRun? running = board.ActiveRun(project.Id);
        IReadOnlyList<ScriptMenuEntry>? entries = (_listing as ScriptMenuListing.Listed)?.Entries;

        var cards = new List<PinnedCardModel>();
        foreach (PinnedAction pin in project.Pinned)
        {
            if (pin.Action == project.Main) continue;

            bool menuGivesIt = entries is null || entries.Any(e => e.GivesPin(pin));
            PinnedCardState state = ActionStates.ForCard(
                pin, running, board.LastResult(project.Id, pin.Action), menuGivesIt, canStart, now);

            string detail = pin.Action.Variant is { } variant ? $"{pin.Script} · {variant}" : pin.Script;
            bool terminalOpen = running is null && TerminalIsOpen(pin.Action);
            cards.Add(new PinnedCardModel(pin.Action, pin.Label, detail, state, terminalOpen));
        }

        Pinned.Apply(new PinnedSectionModel(kind, (_listing as ScriptMenuListing.Unreadable)?.LastLines, cards));
    }

    private PinnedMenuKind MenuKindOf(ProjectEntry project)
    {
        if (!HasScriptMenu(project)) return PinnedMenuKind.NoMenu;
        if (_context.Workspace.Shell is null) return PinnedMenuKind.NoShell;

        return _listing switch
        {
            ScriptMenuListing.NoMenu => PinnedMenuKind.NoMenu,
            ScriptMenuListing.NoShell => PinnedMenuKind.NoShell,
            ScriptMenuListing.Unreadable => PinnedMenuKind.Unreadable,
            _ => PinnedMenuKind.Listed,
        };
    }

    private async Task StartAsync(Func<Task<StartOutcome>> start)
    {
        try
        {
            await start();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
        }
    }

    private void ShowTerminal(ActionRef action)
    {
        _context.Workspace.Runner.TryShowTerminal(_projectId, action);
        RefreshTerminals();
        ApplyActions();
    }

    private void ShowPinFlyout()
    {
        if (Project is not { } project) return;

        Microsoft.UI.Xaml.Controls.Flyout flyout = PinActionFlyout.Build(
            _context, project.Id, _listing, () => ReadListingForFlyoutAsync(project));
        flyout.ShowAt(Pinned.PinButton);
    }

    private async Task<ScriptMenuListing> ReadListingForFlyoutAsync(ProjectEntry project)
    {
        ScriptMenuListing listing = await _context.Workspace.Menus.GetAsync(project, _lifetime.Token);
        _listing = listing;
        if (!_disposed) Apply();
        return listing;
    }
}
