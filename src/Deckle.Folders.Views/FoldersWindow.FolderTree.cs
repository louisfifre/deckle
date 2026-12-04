using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Core;

namespace Deckle.Folders.Views;

// The folder tree of the navigation (spec, Moving among folders 1 and 2): the
// folders of the added folder the window is in, and only those, nested under
// a line beneath the added folders, with the folder the window is in marked.
// A node reads its children when it is expanded, off the UI thread, by the
// rule the Files tool lists by (FolderListing.ListFolders).
public sealed partial class FoldersWindow
{
    // The added folder the tree shows; null when no tree shows (Home).
    private string? _treeRoot;
    private int _treeRequest;
    private Task _treeShown = Task.CompletedTask;

    // The nodes whose children are being read, so a second ask waits for the
    // first rather than reading the folder twice.
    private readonly Dictionary<TreeViewNode, Task> _treeLoads = [];

    // Room kept for what the pane draws above and below its items.
    private const double TreePaneReserve = 64;
    private const double TreeMinHeight = 96;

    private void HookFolderTree()
    {
        Nav.SizeChanged += (_, _) => FitFolderTreeHeight();
        FolderTree.Loaded += (_, _) => ApplyFolderTreeMark();
    }

    private TreeViewNode? _treeMark;

    private void MarkFolderTreeNode(TreeViewNode node)
    {
        _treeMark = node;
        ApplyFolderTreeMark();
    }

    private void ApplyFolderTreeMark()
    {
        if (_treeMark is not { } node || !FolderTree.IsLoaded || FolderTreeHost.Visibility != Visibility.Visible) return;
        if (node.Content is not FolderTreeEntry entry || !ReferenceEquals(TreeNodeOf(entry.Path), node)) return;
        if (!ReferenceEquals(FolderTree.SelectedNode, node)) FolderTree.SelectedNode = node;
    }

    // Shows the tree of the place's added folder, its ancestors expanded and
    // the place selected; no place (Home) shows none. A newer call supersedes
    // an older one.
    private async Task ShowFolderTreeAsync(FolderPlace? place)
    {
        int request = ++_treeRequest;
        if (place is null)
        {
            FolderTree.RootNodes.Clear();
            _treeLoads.Clear();
            _treeMark = null;
            _treeRoot = null;
            UpdateFolderTreeVisibility();
            return;
        }

        if (_treeRoot is null || !FolderPaths.Comparer.Equals(_treeRoot, place.Root.Path))
        {
            FolderTree.RootNodes.Clear();
            _treeLoads.Clear();
            _treeMark = null;
            _treeRoot = place.Root.Path;
            FolderTree.RootNodes.Add(NewTreeNode(place.Root.Name, place.Root.Path));
        }
        UpdateFolderTreeVisibility();
        FitFolderTreeHeightSoon();

        TreeViewNode node = FolderTree.RootNodes[0];
        await LoadChildrenAsync(node);
        if (request != _treeRequest) return;
        node.IsExpanded = true;

        foreach (PathSegment segment in place.Segments.Skip(1))
        {
            await LoadChildrenAsync(node);
            if (request != _treeRequest) return;
            TreeViewNode? child = node.Children.FirstOrDefault(c => IsTreeNodeOf(c, segment.Path));
            // A folder the tree leaves out (a hidden one the person typed the
            // path of) still shows, so the mark is never missing.
            if (child is null)
            {
                child = NewTreeNode(segment.Name, segment.Path);
                node.Children.Add(child);
            }
            node.IsExpanded = true;
            node = child;
        }

        MarkFolderTreeNode(node);
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (request == _treeRequest && FolderTree.ContainerFromNode(node) is FrameworkElement container)
                container.StartBringIntoView();
        });
    }

    private static bool IsTreeNodeOf(TreeViewNode node, string path) =>
        node.Content is FolderTreeEntry entry && FolderPaths.Comparer.Equals(entry.Path, path);

    private static TreeViewNode NewTreeNode(string name, string path) =>
        new() { Content = new FolderTreeEntry(name, path), HasUnrealizedChildren = true };

    private Task LoadChildrenAsync(TreeViewNode node)
    {
        if (!node.HasUnrealizedChildren) return Task.CompletedTask;
        if (_treeLoads.TryGetValue(node, out Task? running)) return running;
        Task load = ReadChildrenAsync(node);
        _treeLoads[node] = load;
        return load;
    }

    // A folder that cannot be read keeps its node, with no children and the
    // reason as its tooltip; nothing here throws.
    private async Task ReadChildrenAsync(TreeViewNode node)
    {
        var entry = (FolderTreeEntry)node.Content;
        FolderListingResult listing;
        try
        {
            listing = await Task.Run(() => FolderListing.ListFolders(entry.Path));
        }
        catch (Exception)
        {
            listing = FolderListingResult.Failed(FolderListingFailure.Unreadable);
        }
        _treeLoads.Remove(node);

        foreach (FolderEntry folder in listing.Entries) node.Children.Add(NewTreeNode(folder.Name, folder.Path));
        node.HasUnrealizedChildren = false;
        entry.Reason = listing.Failure switch
        {
            FolderListingFailure.None => null,
            FolderListingFailure.NotFound => FoldersText.Get("Files_NotFound"),
            FolderListingFailure.AccessDenied => FoldersText.Get("Files_AccessDenied"),
            _ => FoldersText.Get("Files_Unreadable"),
        };
    }

    private void OnFolderTreeExpanding(TreeView sender, TreeViewExpandingEventArgs args) =>
        _ = LoadChildrenAsync(args.Node);

    // A click on a node goes to that folder as entering it from Files does.
    private void OnFolderTreeItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        string? path = args.InvokedItem switch
        {
            TreeViewNode { Content: FolderTreeEntry node } => node.Path,
            FolderTreeEntry entry => entry.Path,
            _ => null,
        };
        if (path is not null) _ = GoToTreeFolderAsync(path);
    }

    private Task GoToTreeFolderAsync(string path)
    {
        if (Place is not { } place || FolderPaths.Comparer.Equals(path, place.Path)) return Task.CompletedTask;
        _pane.CloseIfOverPage();
        return NavigateTo(place.Enter(path));
    }

    // Shown while the pane is open and an added folder is in; the
    // rail of icons has no room for a tree.
    private void UpdateFolderTreeVisibility()
    {
        FolderTreeHost.Visibility = Nav.IsPaneOpen && _treeRoot is not null ? Visibility.Visible : Visibility.Collapsed;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, ApplyFolderTreeMark);
    }

    // The tree takes the height the added folders above it leave, and scrolls
    // on its own past it.
    private void FitFolderTreeHeight()
    {
        // The pinned title line takes its height off the pane too.
        double used = FoldersHeadingLine.Visibility == Visibility.Visible ? FoldersHeadingLine.ActualHeight : 0;
        foreach (object item in Nav.MenuItems)
            if (item is FrameworkElement { Visibility: Visibility.Visible } element) used += element.ActualHeight;
        FolderTree.MaxHeight = Math.Max(TreeMinHeight, Nav.ActualHeight - used - TreePaneReserve);
    }

    private void FitFolderTreeHeightSoon() =>
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, FitFolderTreeHeight);

    private TreeViewNode? TreeNodeOf(string path)
    {
        Queue<TreeViewNode> pending = new(FolderTree.RootNodes);
        while (pending.Count > 0)
        {
            TreeViewNode node = pending.Dequeue();
            if (IsTreeNodeOf(node, path)) return node;
            foreach (TreeViewNode child in node.Children) pending.Enqueue(child);
        }
        return null;
    }

    // The node of that folder expanded as its chevron expands it, and the
    // names of the folders it then lists; null when the tree holds no such
    // node (or shows none).
    public async Task<IReadOnlyList<string>?> ExpandFolderTreeForReviewAsync(string path)
    {
        await _treeShown;
        if (TreeNodeOf(path) is not { } node) return null;
        node.IsExpanded = true;
        await LoadChildrenAsync(node);
        return [.. node.Children.Select(c => ((FolderTreeEntry)c.Content).Name)];
    }

    // A click on the node of that folder, as the tree takes it. False when the
    // tree holds no such node.
    public async Task<bool> InvokeFolderTreeForReviewAsync(string path)
    {
        await _treeShown;
        if (TreeNodeOf(path) is null) return false;
        await GoToTreeFolderAsync(path);
        return true;
    }

    // The names of the tree that draw past the tree's right edge, where the
    // pane cuts them mid-letter instead of ending them with an ellipsis;
    // empty when every name fits or is trimmed.
    public IReadOnlyList<string> FolderTreeOverflowForReview()
    {
        List<string> overflowing = [];
        if (FolderTreeHost.Visibility != Visibility.Visible || FolderTree.ActualWidth <= 0) return overflowing;
        Queue<DependencyObject> pending = new([FolderTree]);
        while (pending.Count > 0)
        {
            DependencyObject current = pending.Dequeue();
            int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(current);
            for (int i = 0; i < count; i++) pending.Enqueue(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(current, i));
            if (current is not TextBlock { ActualWidth: > 0 } text || text.Visibility != Visibility.Visible) continue;
            Windows.Foundation.Rect r = text.TransformToVisual(FolderTree).TransformBounds(new Windows.Foundation.Rect(0, 0, text.ActualWidth, text.ActualHeight));
            if (r.Right > FolderTree.ActualWidth + 0.5) overflowing.Add(text.Text);
        }
        return overflowing;
    }

    // What the self-check reads: the folder the tree marks, once the tree
    // has settled; null when no tree shows.
    public async Task<string?> FolderTreeMarkForReviewAsync()
    {
        await _treeShown;
        return FolderTreeHost.Visibility == Visibility.Visible
            ? (FolderTree.SelectedNode?.Content as FolderTreeEntry)?.Path
            : null;
    }
}
