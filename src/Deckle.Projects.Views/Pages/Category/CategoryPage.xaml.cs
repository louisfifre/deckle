using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal sealed partial class CategoryPage : Page, IProjectsPage
{
    private readonly ProjectsContext _context;
    private readonly string _categoryId;
    private readonly CancellationTokenSource _lifetime = new();

    private int _rebuildQueued;
    private bool _disposed;

    public CategoryPage(ProjectsContext context, string categoryId)
    {
        _context = context;
        _categoryId = categoryId;
        InitializeComponent();

        BreadcrumbHost.Content = Breadcrumb.ForCategoryPage(_context);

        TitleEditor.TextStyle = (Style)Application.Current.Resources["TitleTextBlockStyle"];
        AutomationProperties.SetName(TitleEditor, ProjectsText.Get("Category_Rename"));
        TitleEditor.Committed += OnTitleCommitted;

        DeleteLabel.Text = ProjectsText.Get("Category_Delete");
        DeleteFlyout.Opening += OnDeleteFlyoutOpening;
        DeleteConfirmButton.Content = ProjectsText.Get("Category_DeleteConfirm");
        EmptyText.Text = ProjectsText.Get("Category_Empty");

        _context.Store.Changed += OnStoreChanged;
        _context.Workspace.Readings.ReadingChanged += OnReadingChanged;
        _context.Workspace.Board.Changed += OnBoardChanged;

        try
        {
            Wire();
            _ = ReadAsync(Build());
        }
        catch (Exception)
        {
            Dispose();
            throw;
        }
    }

    public async Task RefreshAsync(RefreshReason reason)
    {
        await ReadAsync(ProjectsHere());
        if (!_disposed) RefreshAllRows();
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

    private IReadOnlyList<ProjectEntry> ProjectsHere() => _context.Store.ProjectsIn(_categoryId);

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

    private void OnTitleCommitted(string text)
    {
        _context.Store.RenameCategory(_categoryId, text);
        if (_context.Store.FindCategory(_categoryId) is { } category) TitleEditor.Text = category.Name;
    }

    private void OnStoreChanged()
    {
        if (Interlocked.Exchange(ref _rebuildQueued, 1) == 1) return;
        _context.Dispatch(() =>
        {
            Interlocked.Exchange(ref _rebuildQueued, 0);
            if (_disposed) return;
            _ = ReadAsync(Build());
        });
    }

    private void OnReadingChanged(string projectId) =>
        _context.Dispatch(() =>
        {
            if (!_disposed) RowOf(projectId)?.Refresh();
        });

    private void OnBoardChanged(string projectId) =>
        _context.Dispatch(() =>
        {
            if (!_disposed) RowOf(projectId)?.Refresh();
        });
}
