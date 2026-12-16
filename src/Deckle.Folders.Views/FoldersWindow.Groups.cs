using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Folders.Views;

public sealed partial class FoldersWindow
{
    private const string AddFolderGlyph = "\uE8F4";
    private const string GroupGlyph = "\uE8F1";
    private const string RenameGroupGlyph = "\uE8AC";

    private readonly HashSet<string> _collapsedGroups = [];

    private bool _paneTransition;

    private GroupItem NewGroupItem()
    {
        var name = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        Button more = MoreButton();
        Grid content = GroupItemContent(out FrameworkElement chevron, name);
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(MoreSlotWidth) });
        Grid.SetColumn(more, 2);
        content.Children.Add(more);

        var item = new NavigationViewItem
        {
            Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            SelectsOnInvoked = false,
        };
        var group = new GroupItem(item, name, content, chevron, more);
        more.Click += (_, _) => ShowGroupMenu(group, more, null);
        item.ContextRequested += (_, args) =>
        {
            args.Handled = true;
            if (args.TryGetPosition(item, out Windows.Foundation.Point at)) ShowGroupMenu(group, item, at);
            else ShowGroupMenu(group, item, null);
        };
        return group;
    }

    private void OnGroupExpansionChanged(NavigationViewItemBase? container, bool expanded)
    {
        if (_paneTransition || _settlingExpansion || !Nav.IsPaneOpen) return;
        if (container is not NavigationViewItem { Tag: FolderGroup group }) return;
        if (expanded) _collapsedGroups.Remove(group.Id);
        else _collapsedGroups.Add(group.Id);
    }

    private MenuFlyout BuildAddMenu()
    {
        var menu = new MenuFlyout();
        menu.Items.Add(MenuItem(FoldersText.Get("Folders_Add"), AddFolderGlyph, () => _ = PickAndAddFolderAsync()));
        menu.Items.Add(MenuItem(FoldersText.Get("Folders_AddGroup"), GroupGlyph, () => _ = NewGroupAsync(null)));
        return menu;
    }

    private void ShowAddMenu() => BuildAddMenu().ShowAt(AddAnchor, AddMenuOptions);

    private void OnAddButtonClick(object sender, RoutedEventArgs e) => ShowAddMenu();

    private FrameworkElement AddAnchor => Nav.IsPaneOpen ? AddButton : AddItem;

    private FlyoutShowOptions AddMenuOptions => new()
    {
        Placement = Nav.IsPaneOpen ? FlyoutPlacementMode.BottomEdgeAlignedRight : FlyoutPlacementMode.RightEdgeAlignedTop,
    };

    private MenuFlyoutSubItem BuildGroupSubMenu(string folderPath)
    {
        var sub = new MenuFlyoutSubItem
        {
            Text = FoldersText.Get("Folders_GroupMenu"),
            Icon = new FontIcon { Glyph = GroupGlyph },
        };
        AutomationProperties.SetAutomationId(sub, GroupSubMenuId);
        string? current = _folders.Find(folderPath)?.GroupId;
        bool inKnownGroup = current is not null && _folders.Groups.Any(g => g.Id == current);

        RadioChoiceMenuItem Choice(string text, string? groupId, bool isChecked)
        {
            var radio = new RadioChoiceMenuItem { Text = text, IsChecked = isChecked };
            AutomationProperties.SetAutomationId(radio, GroupChoiceId(groupId));
            radio.Click += (_, _) => MoveFolderToGroup(folderPath, groupId);
            return radio;
        }

        sub.Items.Add(Choice(FoldersText.Get("Folders_NoGroup"), null, !inKnownGroup));
        foreach (FolderGroup group in _folders.Groups)
            sub.Items.Add(Choice(group.Name, group.Id, inKnownGroup && group.Id == current));
        sub.Items.Add(new MenuFlyoutSeparator());
        var newGroup = new MenuFlyoutItem { Text = FoldersText.Get("Folders_NewGroup") };
        AutomationProperties.SetAutomationId(newGroup, NewGroupChoiceId);
        newGroup.Click += (_, _) => _ = NewGroupAsync(folderPath);
        sub.Items.Add(newGroup);
        return sub;
    }

    private MenuFlyout BuildGroupMenu(GroupItem parts)
    {
        string groupId = parts.Group.Id;
        var menu = new MenuFlyout();
        MenuFlyoutItem rename = MenuItem(FoldersText.Get("Folders_RenameGroup"), RenameGroupGlyph,
            () => _ = RenameGroupAsync(groupId));
        AutomationProperties.SetAutomationId(rename, RenameGroupEntryId);
        menu.Items.Add(rename);
        menu.Items.Add(new MenuFlyoutSeparator());
        MenuFlyoutItem remove = MenuItem(FoldersText.Get("Folders_RemoveGroup"), RemoveGlyph, () => RemoveGroup(groupId));
        AutomationProperties.SetAutomationId(remove, RemoveGroupEntryId);
        string hint = FoldersText.Get("Folders_RemoveGroupHint");
        ToolTipService.SetToolTip(remove, hint);
        AutomationProperties.SetHelpText(remove, hint);
        menu.Items.Add(remove);
        return menu;
    }

    private void ShowGroupMenu(GroupItem parts, FrameworkElement anchor, Windows.Foundation.Point? at)
    {
        if (!_folders.Groups.Any(g => g.Id == parts.Group.Id)) return;
        MenuFlyout menu = BuildGroupMenu(parts);
        if (_reviewMenusInWindow)
        {
            ShowReviewMenu(menu, anchor, FlyoutPlacementMode.BottomEdgeAlignedRight);
            return;
        }
        if (at is { } position) menu.ShowAt(anchor, new FlyoutShowOptions { Position = position });
        else menu.ShowAt(anchor, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight });
    }

    private void MoveFolderToGroup(string folderPath, string? groupId)
    {
        if (_folders.MoveToGroup(folderPath, groupId) is null) return;
        SyncFolderItems();
    }

    private async Task NewGroupAsync(string? moveFolderPath)
    {
        if (Content?.XamlRoot is not { } root) return;
        string? name = await FolderGroupDialog.AskAsync(root, null, n => _folders.IsGroupNameTaken(n));
        if (name is not null) CreateGroup(name, moveFolderPath);
    }

    private FolderGroup CreateGroup(string name, string? moveFolderPath)
    {
        FolderGroup group = _folders.AddGroup(name);
        if (moveFolderPath is not null) _folders.MoveToGroup(moveFolderPath, group.Id);
        SyncFolderItems();
        return group;
    }

    private async Task RenameGroupAsync(string groupId)
    {
        if (Content?.XamlRoot is not { } root) return;
        FolderGroup? group = _folders.Groups.FirstOrDefault(g => g.Id == groupId);
        if (group is null) return;
        string? name = await FolderGroupDialog.AskAsync(root, group.Name, n => _folders.IsGroupNameTaken(n, groupId));
        if (name is null || _folders.RenameGroup(groupId, name) is null) return;
        SyncFolderItems();
    }

    private void RemoveGroup(string groupId)
    {
        if (!_folders.RemoveGroup(groupId)) return;
        _collapsedGroups.Remove(groupId);
        SyncFolderItems();
    }

    public string CreateGroupForReview(string name) => CreateGroup(name, null).Id;

    public bool MoveFolderToGroupForReview(string path, string? groupId)
    {
        string normalized = FolderPaths.Normalize(path);
        MoveFolderToGroup(normalized, groupId);
        return _folders.Find(normalized)?.GroupId == groupId;
    }

    public string? FolderGroupIdForReview(string path) => _folders.Find(FolderPaths.Normalize(path))?.GroupId;

    public bool IsGroupExpandedForReview(string groupId) =>
        _groupItems.FirstOrDefault(g => g.Group.Id == groupId)?.Item.IsExpanded == true;

    public string? GroupTooltipForReview(string groupId) =>
        _groupItems.FirstOrDefault(g => g.Group.Id == groupId) is { } parts
            ? ToolTipService.GetToolTip(parts.Item) as string
            : null;

    public string? PaneOrderMismatchForReview()
    {
        List<string> actual = [];
        foreach (object top in Nav.MenuItems.Skip(PaneLeadingItems))
        {
            if (top is not NavigationViewItem { Tag: { } tag } item) continue;
            if (tag is AddedFolder folder) actual.Add(folder.Path);
            else if (tag is FolderGroup group)
            {
                actual.Add("group " + group.Name);
                actual.AddRange(item.MenuItems.OfType<NavigationViewItem>().Select(i => ((AddedFolder)i.Tag).Path));
            }
        }

        FolderGrouping grouping = Grouping;
        List<string> expected =
        [
            .. grouping.Groups.SelectMany(g => g.Folders.Select(f => f.Path).Prepend("group " + g.Group.Name)),
            .. grouping.Ungrouped.Select(f => f.Path),
        ];
        if (actual.SequenceEqual(expected, FolderPaths.Comparer)) return null;
        return $"The pane holds [{string.Join(" | ", actual)}], the grouping gives [{string.Join(" | ", expected)}].";
    }

    public bool AddButtonOnTitleLineForReview()
    {
        if (!Nav.IsPaneOpen || !AddButton.IsLoaded || !FoldersHeadingDrawn()) return false;
        Windows.Foundation.Rect button = AddButton.TransformToVisual(Nav).TransformBounds(
            new Windows.Foundation.Rect(0, 0, AddButton.ActualWidth, AddButton.ActualHeight));
        Windows.Foundation.Rect title = FoldersHeadingText.TransformToVisual(Nav).TransformBounds(
            new Windows.Foundation.Rect(0, 0, FoldersHeadingText.ActualWidth, FoldersHeadingText.ActualHeight));
        double buttonMiddle = button.Top + button.Height / 2;
        return buttonMiddle >= title.Top && buttonMiddle <= title.Bottom && button.Left >= title.Left + title.Width - 1;
    }

    public async Task<string?> CheckAddButtonPinnedForReviewAsync()
    {
        if (!Nav.IsPaneOpen || !AddButton.IsLoaded) return "The plus button is not drawn: the pane is not open.";
        Microsoft.UI.Xaml.Controls.ScrollViewer? list = FindDescendant<Microsoft.UI.Xaml.Controls.ScrollViewer>(
            Nav, v => v.Name == "MenuItemsScrollViewer");
        if (list is null) return "The pane's scrolling list of folders was not found.";
        Windows.Foundation.Rect Bounds() => AddButton.TransformToVisual(Nav).TransformBounds(
            new Windows.Foundation.Rect(0, 0, AddButton.ActualWidth, AddButton.ActualHeight));
        Windows.Foundation.Rect before = Bounds();
        list.ChangeView(null, list.ScrollableHeight, null, disableAnimation: true);
        await Task.Delay(300);
        Windows.Foundation.Rect after = Bounds();
        for (DependencyObject? up = AddButton; up is not null; up = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(up))
            if (ReferenceEquals(up, list)) return "The plus button is inside the scrolling list of folders.";
        if (Math.Abs(before.Top - after.Top) > 0.5) return $"The plus button moved from {before.Top} to {after.Top} when the pane scrolled.";
        bool inside = after.Top >= 0 && after.Bottom <= Nav.ActualHeight && after.Left >= 0 && after.Right <= Nav.ActualWidth;
        return inside ? null : "The plus button is not inside the pane once it is scrolled.";
    }

    private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> match) where T : DependencyObject
    {
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T found && match(found)) return found;
            if (FindDescendant(child, match) is { } deeper) return deeper;
        }
        return null;
    }

    private bool FoldersHeadingDrawn() =>
        FoldersHeadingLine.Visibility == Visibility.Visible && FoldersHeadingText.ActualWidth > 0 && AddButton.ActualWidth > 0;

    public IconTint? FolderTintForReview(string path) => _folders.Find(FolderPaths.Normalize(path))?.Icon.Tint;

    public IReadOnlyList<string> ShowAddMenuForReview()
    {
        _reviewMenu?.Hide();
        MenuFlyout menu = BuildAddMenu();
        ShowReviewMenu(menu, AddAnchor, AddMenuOptions.Placement);
        return MenuLabels(menu);
    }

    private ContentDialog? _reviewDialog;

    public async Task<bool> ShowGroupDialogForReviewAsync(string typedName)
    {
        if (Content?.XamlRoot is not { } root) return false;
        var opened = new TaskCompletionSource<ContentDialog>(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = FolderGroupDialog.AskAsync(root, null, n => _folders.IsGroupNameTaken(n), opened.SetResult);
        ContentDialog dialog = await opened.Task;
        var field = (TextBox)((StackPanel)dialog.Content).Children[0];
        for (int loading = 0; !field.IsLoaded && loading < 2000; loading += 50) await Task.Delay(50);
        field.Text = typedName;
        _reviewDialog = dialog;
        for (int waited = 0; !dialog.IsPrimaryButtonEnabled && waited < 2000; waited += 50) await Task.Delay(50);
        return dialog.IsPrimaryButtonEnabled;
    }

    public void CloseGroupDialogForReview()
    {
        _reviewDialog?.Hide();
        _reviewDialog = null;
    }

    private sealed class GroupItem(
        NavigationViewItem item, TextBlock name, Grid content, FrameworkElement chevron, Button more)
        : PaneItem(item, more)
    {
        public FolderGroup Group { get; set; } = null!;

        public void Show(GroupedFolders grouped)
        {
            Group = grouped.Group;
            Item.Tag = grouped.Group;
            name.Text = grouped.Group.Name;

            string label = grouped.Folders.Count == 0
                ? FoldersText.Format("Folders_Group_Empty_Format", grouped.Group.Name)
                : FoldersText.Format("Folders_Group_Format", grouped.Group.Name,
                    string.Join(", ", grouped.Folders.Select(f => f.Name)));
            if (Equals(ToolTipService.GetToolTip(Item), label)) return;
            ToolTipService.SetToolTip(Item, label);
            AutomationProperties.SetName(Item, label);
        }

        public override void SetPaneOpen(bool open)
        {
            base.SetPaneOpen(open);
            chevron.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            content.ColumnSpacing = open ? 0 : PaneColumnSpacing;
        }
    }
}
