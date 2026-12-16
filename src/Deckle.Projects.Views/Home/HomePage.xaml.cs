using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class HomePage : Page, IProjectsPage
{
    private readonly ProjectsContext _context;
    private readonly CancellationTokenSource _lifetime = new();

    private readonly HashSet<string> _read = [];

    private int _rebuildQueued;
    private bool _disposed;

    public HomePage(ProjectsContext context)
    {
        _context = context;
        InitializeComponent();

        TitleText.Text = ProjectsText.Get("Home_Title");
        NewCategoryLabel.Text = ProjectsText.Get("Home_NewCategory");
        AddLabel.Text = ProjectsText.Get("Home_AddProject");
        EmptyState.AddRequested += () => _ = AddProjectAsync();

        _context.Store.Changed += OnStoreChanged;
        _context.Workspace.Readings.ReadingChanged += OnReadingChanged;
        _context.Workspace.Board.Changed += OnBoardChanged;

        try
        {
            Build();
        }
        catch (Exception)
        {
            Dispose();
            throw;
        }
    }

    public async Task RefreshAsync(RefreshReason reason)
    {
        IReadOnlyList<ProjectEntry> shown = AllShown();
        foreach (ProjectEntry project in shown) _read.Add(project.Id);
        await ReadAsync(shown);
        if (!_disposed) RefreshAllCards();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _context.Store.Changed -= OnStoreChanged;
        _context.Workspace.Readings.ReadingChanged -= OnReadingChanged;
        _context.Workspace.Board.Changed -= OnBoardChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private void OnShownChanged(IReadOnlyList<ProjectEntry> shown)
    {
        List<ProjectEntry> fresh = [.. shown.Where(p => _read.Add(p.Id))];
        if (fresh.Count > 0) _ = ReadAsync(fresh);
    }

    private async Task ReadAsync(IReadOnlyList<ProjectEntry> projects)
    {
        if (projects.Count == 0 || _lifetime.IsCancellationRequested) return;
        try
        {
            await _context.RefreshReadingsAsync(projects, _lifetime.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnStoreChanged()
    {
        if (Interlocked.Exchange(ref _rebuildQueued, 1) == 1) return;
        _context.Dispatch(() =>
        {
            Interlocked.Exchange(ref _rebuildQueued, 0);
            if (!_disposed) Build();
        });
    }

    private void OnReadingChanged(string projectId) =>
        _context.Dispatch(() =>
        {
            if (!_disposed) RefreshCard(projectId);
        });

    private void OnBoardChanged(string projectId) =>
        _context.Dispatch(() =>
        {
            if (!_disposed) RefreshCard(projectId);
        });

    private void RefreshCard(string projectId)
    {
        foreach (CategorySection section in _categorySections) section.Cards.Refresh(projectId);
        _fold?.Cards.Refresh(projectId);
    }

    private void RefreshAllCards()
    {
        foreach (CategorySection section in _categorySections) section.Cards.RefreshAll();
        _fold?.Cards.RefreshAll();
    }

    private IReadOnlyList<ProjectEntry> AllShown()
    {
        List<ProjectEntry> shown = [.. _categorySections.SelectMany(s => s.Cards.Shown)];
        if (_fold is not null) shown.AddRange(_fold.Cards.Shown);
        return shown;
    }
}
