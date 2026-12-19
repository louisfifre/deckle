using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    public string CurrentKindForReview => KindOf(_history.Current ?? new ProjectsTarget.Home());

    public bool CanGoBackForReview => _history.CanGoBack;

    public bool BackButtonShownForReview => AppTitleBar.IsBackButtonVisible;

    public bool PaneToggleShownForReview => AppTitleBar.IsPaneToggleButtonVisible;

    public bool IsPaneOpenForReview => _pane.IsOpen;

    public void SetPaneOpenForReview(bool open) => _pane.SetOpen(open);

    public IReadOnlyList<string> PaneOutlineForReview
    {
        get
        {
            List<string> lines = [];
            void Walk(IList<object> items, int level)
            {
                foreach (object entry in items)
                {
                    if (entry is not NavigationViewItem item) continue;
                    lines.Add(new string(' ', level) + item.Content);
                    Walk(item.MenuItems, level + 1);
                }
            }
            Walk(Nav.MenuItems, 0);
            return lines;
        }
    }

    public void ShowHomeForReview() => NavigateWithoutMotion(new ProjectsTarget.Home());

    private void NavigateWithoutMotion(ProjectsTarget target)
    {
        _showWithoutMotion = true;
        try { NavigateTo(target); }
        finally { _showWithoutMotion = false; }
    }

    public Task RefreshForReviewAsync() => RefreshPageAsync(RefreshReason.Requested);

    public bool HomeIsEmptyForReview => (_page as HomePage)?.IsEmptyStateShown ?? false;

    public void SetWithoutCategoryOpenForReview(bool open) => (_page as HomePage)?.SetFoldOpenForReview(open);

    public bool ShowCardMenuForReview(string projectName)
    {
        if ((_page as HomePage)?.CardForReview(projectName) is not { } card) return false;
        card.ShowMenuForReview();
        return true;
    }

    public int HomeColumnsForReview => (_page as HomePage)?.FirstGridColumnsForReview ?? 0;

    public bool HomeShowsMoreTileForReview => (_page as HomePage)?.FirstGridShowsMoreTileForReview ?? false;

    public Windows.Foundation.Size ContentSizeForReview =>
        Content is FrameworkElement root ? new Windows.Foundation.Size(root.ActualWidth, root.ActualHeight) : default;

    private void ThrowIfPageFailed(string kind)
    {
        if (LastPageFailure is { } failure)
            throw new InvalidOperationException($"The {kind} page failed to show.", failure);
    }

    public void ShowForReview(ProjectsTarget target)
    {
        NavigateWithoutMotion(target);
        ThrowIfPageFailed(KindOf(target));
    }
}
