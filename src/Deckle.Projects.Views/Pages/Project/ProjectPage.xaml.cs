using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class ProjectPage : Page, IProjectsPage
{
    private readonly ProjectsContext _context;
    private readonly string _projectId;
    private readonly CancellationTokenSource _lifetime = new();

    private ScriptMenuListing? _listing;

    private AgentEstimate? _agent;
    private bool _agentRead;

    private Task _initialLoad = Task.CompletedTask;
    private bool _disposed;

    public ProjectPage(ProjectsContext context, string projectId, bool beginRename)
    {
        _context = context;
        _projectId = projectId;
        InitializeComponent();

        ConfigureHeader();
        ConfigureActions();

        _context.Store.Changed += OnStoreChanged;
        _context.Workspace.Readings.ReadingChanged += OnReadingChanged;
        _context.Workspace.Board.Changed += OnBoardChanged;

        try
        {
            if (Project is { } opened) ProbeDiskIfUnread(opened);
            Apply();
            StartTimer();
            RefreshTerminals();

            if (beginRename) NameEditor.BeginEdit();

            _initialLoad = LoadAsync(refreshMenu: false, estimateAgent: true);
        }
        catch (Exception)
        {
            Dispose();
            throw;
        }
    }

    private ProjectEntry? Project => _context.Store.Find(_projectId);

    public Task RefreshAsync(RefreshReason reason)
    {
        RefreshTerminals();
        return reason == RefreshReason.Requested
            ? LoadAsync(refreshMenu: true, estimateAgent: true)
            : LoadAsync(refreshMenu: _listing is not ScriptMenuListing.Listed, estimateAgent: false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTimer();
        _context.Store.Changed -= OnStoreChanged;
        _context.Workspace.Readings.ReadingChanged -= OnReadingChanged;
        _context.Workspace.Board.Changed -= OnBoardChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private async Task LoadAsync(bool refreshMenu, bool estimateAgent)
    {
        if (_disposed || Project is not { } project) return;

        try
        {
            await _probing;
            Task reading = _context.RefreshReadingsAsync([project], _lifetime.Token);
            if (FolderIsMissing(project)) await reading;

            await Task.WhenAll(
                reading,
                ReadMenuAsync(project, refreshMenu),
                estimateAgent ? EstimateAgentAsync(project) : Task.CompletedTask);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
        }

        if (!_disposed) Apply();
    }

    private async Task ReadMenuAsync(ProjectEntry project, bool refresh)
    {
        if (FolderIsMissing(project))
        {
            _listing = null;
            return;
        }

        ScriptMenuCache menus = _context.Workspace.Menus;
        try
        {
            _listing = await (refresh ? menus.RefreshAsync(project, _lifetime.Token) : menus.GetAsync(project, _lifetime.Token));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            DeckleProjectsSource.Log.ProjectsPageFailed("project", ExceptionTypeName.Of(ex));
            _listing = new ScriptMenuListing.Unreadable("");
        }
    }

    private async Task EstimateAgentAsync(ProjectEntry project)
    {
        if (FolderIsMissing(project)) return;

        _agent = await _context.Workspace.EstimateAgentTokensAsync(project.Id, _lifetime.Token);
        _agentRead = true;
    }

    private void Apply()
    {
        if (_disposed || Project is not { } project) return;

        bool missing = FolderIsMissing(project);
        ApplyHeader(project, missing);
        ApplyMissing(missing);
        if (missing) return;

        bool unknown = FolderIsUnknown(project);
        Readouts.Visibility = unknown ? Visibility.Collapsed : Visibility.Visible;
        OpenIn.Visibility = unknown ? Visibility.Collapsed : Visibility.Visible;
        if (unknown)
        {
            Pinned.Visibility = Visibility.Collapsed;
            return;
        }

        ApplyReadouts(project);
        ApplyOpenIn(project);
        ApplyPinned(project);
    }

    private void OnStoreChanged() => _context.Dispatch(Apply);

    private void OnReadingChanged(string projectId)
    {
        if (projectId == _projectId) _context.Dispatch(Apply);
    }

    private void OnBoardChanged(string projectId)
    {
        if (projectId != _projectId) return;
        _context.Dispatch(() =>
        {
            ApplyActions();
            RefreshTerminals();
        });
    }

    private void ApplyActions()
    {
        if (_disposed || Project is not { } project) return;
        bool missing = FolderIsMissing(project);
        ApplyHeaderAction(project, missing);
        if (!missing) ApplyPinned(project);
    }
}
