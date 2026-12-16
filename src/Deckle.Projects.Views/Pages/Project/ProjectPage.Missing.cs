using Microsoft.UI.Xaml;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage
{
    private sealed record DiskProbe(bool FolderExists, bool HasMenu);

    private DiskProbe? _probe;
    private Task _probing = Task.CompletedTask;

    private void ProbeDiskIfUnread(ProjectEntry project)
    {
        if (_context.Workspace.Readings.Get(project.Id) is not null) return;

        string path = project.Path;
        _probing = Task.Run(() =>
        {
            _probe = new DiskProbe(Directory.Exists(path), File.Exists(Path.Combine(path, "scripts", "menu.ps1")));
            _context.Dispatch(() =>
            {
                if (!_disposed) Apply();
            });
        });
    }

    private bool FolderIsUnknown(ProjectEntry project) =>
        _context.Workspace.Readings.Get(project.Id) is null && _probe is null;

    private bool FolderIsMissing(ProjectEntry project)
    {
        ProjectReading? reading = _context.Workspace.Readings.Get(project.Id);
        return reading is null ? _probe is { FolderExists: false } : reading.Folder == FolderState.Missing;
    }

    private void ApplyMissing(bool missing)
    {
        MissingText.Text = ProjectsText.Get("Project_Missing");
        MissingText.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;

        Visibility rest = missing ? Visibility.Collapsed : Visibility.Visible;
        Readouts.Visibility = rest;
        OpenIn.Visibility = rest;
        if (missing) Pinned.Visibility = Visibility.Collapsed;
    }
}
