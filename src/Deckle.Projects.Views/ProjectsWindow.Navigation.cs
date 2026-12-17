using System.Diagnostics;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Deckle.Core;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    private readonly NavigationHistory<ProjectsTarget> _history = new();
    private IProjectsPage? _page;

    public Exception? LastPageFailure { get; private set; }

    void IProjectsHost.NavigateTo(ProjectsTarget target) => NavigateTo(target);

    void IProjectsHost.GoBack() => GoBack();

    private void NavigateTo(ProjectsTarget target)
    {
        if (_history.Navigate(target.Place)) ShowCurrent(target.BeginsRename);
    }

    private void GoBack()
    {
        if (_history.GoBack() is not null) ShowCurrent();
    }

    private void ShowCurrent(bool beginRename = false)
    {
        ProjectsTarget target = _history.Current!;
        string kind = KindOf(target);
        var clock = Stopwatch.StartNew();

        _page?.Dispose();
        _page = null;
        LastPageFailure = null;

        try
        {
            Page page = CreatePage(target, beginRename);
            _page = (IProjectsPage)page;
            PageHost.ContentTransitions = PageTransitions();
            PageHost.Content = page;
            DeckleProjectsSource.Log.ProjectsPageShown(kind, clock.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            LastPageFailure = ex;
            DeckleProjectsSource.Log.ProjectsPageFailed(kind, ExceptionTypeName.Of(ex));
            PageHost.Content = FailureMessage();
        }

        UpdateChrome();
        SelectPaneItem();
    }

    // WinUI 3 does not read the Windows "Animation effects" preference for page transitions: read it when the page is shown.
    private static readonly Windows.UI.ViewManagement.UISettings WindowsSettings = new();

    private bool _showWithoutMotion;

    private TransitionCollection PageTransitions()
    {
        bool animate;
        try { animate = WindowsSettings.AnimationsEnabled; }
        catch (Exception) { animate = true; }
        var transitions = new TransitionCollection();
        if (animate && !_showWithoutMotion)
            transitions.Add(new NavigationThemeTransition { DefaultNavigationTransitionInfo = new DrillInNavigationTransitionInfo() });
        return transitions;
    }

    private Page CreatePage(ProjectsTarget target, bool beginRename) => target switch
    {
        ProjectsTarget.Category category => new CategoryPage(_context, category.CategoryId),
        ProjectsTarget.Project project => new ProjectPage(_context, project.ProjectId, beginRename),
        _ => new HomePage(_context),
    };

    private static string KindOf(ProjectsTarget target) => target switch
    {
        ProjectsTarget.Category => "category",
        ProjectsTarget.Project => "project",
        _ => "home",
    };

    private static UIElement FailureMessage()
    {
        var message = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(32),
            Spacing = 8,
            MaxWidth = 584,
        };
        message.Children.Add(new TextBlock
        {
            Text = ProjectsText.Get("Window_PageFailed"),
            Style = (Style)Application.Current.Resources["BodyLargeTextBlockStyle"],
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        TextBlock hint = Themed.Text("TextFillColorSecondaryBrush");
        hint.Text = ProjectsText.Get("Window_PageFailedHint");
        hint.TextAlignment = TextAlignment.Center;
        hint.TextWrapping = TextWrapping.Wrap;
        message.Children.Add(hint);
        return message;
    }

    private int _storeChangeQueued;

    private void OnStoreChanged()
    {
        if (Interlocked.Exchange(ref _storeChangeQueued, 1) == 1) return;
        _context.Dispatch(() =>
        {
            Interlocked.Exchange(ref _storeChangeQueued, 0);
            RebuildPane();
            PruneHistory();
            UpdateChrome();
        });
    }

    private void PruneHistory()
    {
        ProjectStore store = _workspace.Store;
        bool currentGone = _history.Forget(target => target switch
        {
            ProjectsTarget.Project project => store.Find(project.ProjectId) is null,
            ProjectsTarget.Category category => store.FindCategory(category.CategoryId) is null,
            _ => false,
        });
        if (currentGone) NavigateTo(new ProjectsTarget.Home());
    }

    private void OnBackRequested(TitleBar sender, object args) => GoBack();
}
