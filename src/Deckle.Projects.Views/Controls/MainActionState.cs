namespace Deckle.Projects.Views;

internal enum MainActionStatus
{
    Idle,

    Running,

    Failed,
}

internal sealed record MainActionState(string Label, bool Enabled, MainActionStatus Status)
{
    public static MainActionState? Of(ProjectsWorkspace workspace, ProjectEntry project)
    {
        PinnedAction? main = project.MainAction;
        if (main is null) return null;

        ProjectReading? reading = workspace.Readings.Get(project.Id);
        if (reading?.Folder == FolderState.Missing) return null;

        ActionRun? running = workspace.Board.ActiveRun(project.Id);
        ActionResult? last = workspace.Board.LastResult(project.Id, main.Action);

        bool menuThere = reading is null || reading.HasScriptMenu;
        IReadOnlyList<ScriptMenuEntry>? listed = workspace.Menus.Cached(project.Id);
        bool menuGivesIt = listed is null || listed.Any(e => e.GivesPin(main));
        bool enabled = running is null && menuThere && menuGivesIt && workspace.Shell is not null;

        MainActionStatus status = running is not null ? MainActionStatus.Running
            : last?.IsFailure == true ? MainActionStatus.Failed
            : MainActionStatus.Idle;
        return new MainActionState(main.Label, enabled, status);
    }
}
