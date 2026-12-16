using Deckle.Shell.WindowChrome;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

public sealed partial class ProjectsWindow
{
    private NavigationPane _pane = null!;
    private bool _rebuildingPane;

    private readonly Dictionary<string, bool> _nodeOpen = [];

    private const string WithoutCategoryKey = "without-a-category";

    private void AttachPane() => _pane = NavigationPane.Attach(Nav, windowKey: "projects", openAtFirst: false);

    private void OnPaneToggleRequested(TitleBar sender, object args) => _pane.Toggle();

    private void RebuildPane()
    {
        _rebuildingPane = true;
        try
        {
            ProjectStore store = _workspace.Store;
            Nav.MenuItems.Clear();

            Nav.MenuItems.Add(new NavigationViewItem
            {
                Content = ProjectsText.Get("Pane_AllProjects"),
                Icon = new FontIcon { Glyph = ProjectsGlyphs.Home },
                Tag = new ProjectsTarget.Home(),
            });
            Nav.MenuItems.Add(new NavigationViewItemSeparator());

            foreach (ProjectCategory category in store.Categories)
            {
                var node = new NavigationViewItem
                {
                    Content = category.Name,
                    Icon = new FontIcon { Glyph = ProjectsGlyphs.Folder },
                    Tag = new ProjectsTarget.Category(category.Id),
                };
                AddProjects(node, store.ProjectsIn(category.Id));
                node.IsExpanded = _nodeOpen.GetValueOrDefault(category.Id, true);
                Nav.MenuItems.Add(node);
            }

            IReadOnlyList<ProjectEntry> loose = store.ProjectsIn(null);
            if (loose.Count > 0)
            {
                var node = new NavigationViewItem
                {
                    Content = ProjectsText.Get("Pane_WithoutCategory"),
                    Icon = new FontIcon { Glyph = ProjectsGlyphs.Folder },
                    Tag = WithoutCategoryKey,
                    SelectsOnInvoked = false,
                };
                AddProjects(node, loose);
                node.IsExpanded = _nodeOpen.GetValueOrDefault(WithoutCategoryKey, false);
                Nav.MenuItems.Add(node);
            }
        }
        finally
        {
            _rebuildingPane = false;
        }
        NavigationPane.FitToLabels(Nav);
        SelectPaneItem();
    }

    private static void AddProjects(NavigationViewItem node, IReadOnlyList<ProjectEntry> projects)
    {
        foreach (ProjectEntry project in projects)
        {
            var item = new NavigationViewItem
            {
                Content = project.DisplayName,
                Tag = new ProjectsTarget.Project(project.Id),
            };
            ToolTipService.SetToolTip(item, project.Path);
            node.MenuItems.Add(item);
        }
    }

    private void SelectPaneItem()
    {
        if (_history.Current is not { } place) return;
        Nav.SelectedItem = FindPaneItem(Nav.MenuItems, place);
    }

    private static NavigationViewItem? FindPaneItem(IList<object> items, ProjectsTarget place)
    {
        foreach (object entry in items)
        {
            if (entry is not NavigationViewItem item) continue;
            if (item.Tag is ProjectsTarget tag && tag.Equals(place)) return item;
            if (FindPaneItem(item.MenuItems, place) is { } child) return child;
        }
        return null;
    }

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer?.Tag is not ProjectsTarget target) return;
        NavigateTo(target);
        _pane.CloseIfOverPage();
    }

    private void OnNavExpanding(NavigationView sender, NavigationViewItemExpandingEventArgs args) =>
        RememberNode(args.ExpandingItemContainer, true);

    private void OnNavCollapsed(NavigationView sender, NavigationViewItemCollapsedEventArgs args) =>
        RememberNode(args.CollapsedItemContainer, false);

    private void RememberNode(NavigationViewItemBase node, bool open)
    {
        if (_rebuildingPane) return;
        string? key = node.Tag switch
        {
            ProjectsTarget.Category category => category.CategoryId,
            string without => without,
            _ => null,
        };
        if (key is not null) _nodeOpen[key] = open;
    }
}
