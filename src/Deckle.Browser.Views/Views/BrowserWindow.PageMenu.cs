using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the page's own right-click menu ─────────────────────────
//
// The engine's default menu is not shown: the page's ContextMenuRequested is
// handled, and a WinUI MenuFlyout drawn from the domain's rule (PageMenu) takes
// its place, at the pointer. The key that opens a context menu (the menu key,
// Shift+F10) raises the same event, so it opens this one too.
//
// The engine keeps the work of its own entries (copy, cut, paste, the link and
// the image): the item of the engine that matches is found by its Name, and
// choosing the entry sets SelectedCommandId to its CommandId, which the engine
// runs when the deferral completes. The browser's own entries (Back, Reload,
// Save page as, Print) run the paths of the buttons and the shortcuts, once the
// menu is closed and the deferral completed, so that the engine is not in the
// middle of its event when a dialog opens. The deferral is held while the
// menu is open: the page's request ends when the menu closes.
//
// The menu is drawn in its own popup window (not constrained to the root
// bounds), which is the only way a popup shows over the web view's own window.
// The self-check draws it inside the root instead (PageMenuInRootForReview).
public sealed partial class BrowserWindow
{
    private void PageMenuWire(PanelItem panel, CoreWebView2 core) =>
        core.ContextMenuRequested += (_, args) => OnContextMenuRequested(panel, args);

    // The commands of the entries, by their automation id: what a walk presses.
    private static string PageMenuId(PageMenuCommand command) => $"PageMenu_{command}";

    private static CoreWebView2ContextMenuItem? FindEngineItem(IList<CoreWebView2ContextMenuItem> items, PageMenuCommand command)
    {
        foreach (CoreWebView2ContextMenuItem item in items)
        {
            if (PageMenu.EngineNames(command).Contains(item.Name, StringComparer.Ordinal)) return item;
            if (item.Children.Count > 0 && FindEngineItem(item.Children, command) is { } inner) return inner;
        }
        return null;
    }

    private void OnContextMenuRequested(PanelItem panel, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        if (panel.View is not { CoreWebView2: { } core } view) return;
        Windows.Foundation.Deferral deferral = args.GetDeferral();
        args.Handled = true;
        try
        {
            CoreWebView2ContextMenuTarget target = args.ContextMenuTarget;
            var kind = new PageMenuTarget(
                Link: target.HasLinkUri,
                Selection: target.HasSelection,
                Editable: target.IsEditable,
                Image: target.Kind == CoreWebView2ContextMenuTargetKind.Image,
                CanGoBack: core.CanGoBack);
            ShowPageMenu(view, args, deferral, kind);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            // The page is gone: no menu, and the request ends.
            deferral.Complete();
        }
    }

    private void ShowPageMenu(WebView2 view, CoreWebView2ContextMenuRequestedEventArgs args, Windows.Foundation.Deferral deferral,
        PageMenuTarget target)
    {
        using var gesture = new GestureScope(BrowserGesture.PageMenuOpen);
        // The engine's entries it did not offer (a disabled kind of target) are not drawn.
        IReadOnlyList<PageMenuEntry> entries = PageMenu.Tidy(PageMenu.For(target)
            .Where(e => e.Command is not { } c || !PageMenu.IsEngine(c) || FindEngineItem(args.MenuItems, c) is not null));

        var flyout = new MenuFlyout { ShouldConstrainToRootBounds = PageMenuInRootForReview };
        Action? chosen = null;
        foreach (PageMenuEntry entry in entries)
        {
            if (entry.Command is not { } command)
            {
                flyout.Items.Add(new MenuFlyoutSeparator());
                continue;
            }
            CoreWebView2ContextMenuItem? engine = PageMenu.IsEngine(command) ? FindEngineItem(args.MenuItems, command) : null;
            var item = new MenuFlyoutItem
            {
                Text = BrowserText.Get(PageMenuId(command)),
                IsEnabled = entry.Enabled && (engine?.IsEnabled ?? true),
            };
            AutomationProperties.SetAutomationId(item, PageMenuId(command));
            if (PageMenu.ShortcutText(command) is { Length: > 0 } shortcut) item.KeyboardAcceleratorTextOverride = shortcut;
            item.Click += (_, _) =>
            {
                if (engine is not null) args.SelectedCommandId = engine.CommandId;
                else chosen = () => RunPageMenuCommand(command);
            };
            flyout.Items.Add(item);
        }
        flyout.Closed += (_, _) =>
        {
            deferral.Complete();
            if (chosen is { } run) DispatcherQueue.TryEnqueue(() => run());
        };

        // The engine's location is in the pixels of its own bounds; the flyout's is in the control's units.
        double scale = view.XamlRoot?.RasterizationScale ?? 1;
        PageMenuAnchorForReview = new Windows.Foundation.Point(args.Location.X / scale, args.Location.Y / scale);
        flyout.ShowAt(view, new FlyoutShowOptions { Position = PageMenuAnchorForReview, Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
    }

    // The browser's own entries run what the button or the shortcut runs.
    private void RunPageMenuCommand(PageMenuCommand command)
    {
        switch (command)
        {
            case PageMenuCommand.Back: GoBack(); break;
            case PageMenuCommand.Reload: ReloadShown(); break;
            case PageMenuCommand.SavePage: RunShortcut(ShortcutCommand.SavePage); break;
            case PageMenuCommand.Print: PrintShown(); break;
        }
    }

    // ── What the walk reads and sets ─────────────────────────────────────────

    /// <summary>Whether the next page menus are drawn inside the window's bounds (the self-check's window is
    /// off the screen and no popup window may reach a monitor). In use they are popup windows.</summary>
    public bool PageMenuInRootForReview { get; set; }

    /// <summary>Where the last page menu was anchored, in the web view's own units, from the engine's location.</summary>
    public Windows.Foundation.Point PageMenuAnchorForReview { get; private set; }

    /// <summary>The entries of the page menu now open, once drawn (empty while none is).</summary>
    public async Task<IReadOnlyList<ReviewMenuEntry>> PageMenuEntriesForReviewAsync()
    {
        MenuFlyoutPresenter? presenter = null;
        await WaitForAsync(() => (presenter = OpenMenuPresenters().FirstOrDefault()) is { IsLoaded: true });
        return presenter is null ? [] : Entries(presenter);
    }
}
