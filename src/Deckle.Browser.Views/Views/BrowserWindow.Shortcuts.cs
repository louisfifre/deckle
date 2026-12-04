using Microsoft.UI.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the usual shortcuts ─────────────────────────────────────
//
// The table is the domain's (Shortcuts: a gesture, a command); this file takes
// the keys and runs the command. XAML KeyboardAccelerators do not fire while
// the web content has the keyboard focus (found in step 2), so the window
// handles PreviewKeyDown on its root, which tunnels from whichever element has
// the focus, the web view included when the framework routes the page's keys
// to it. The page's own accelerator keys are off (WebViewSettings), so the
// engine does not take Ctrl+F or F5 for itself. The shortcuts need no web
// message and no script in the page; typing to find does: a script added to
// every page notes what was typed outside a field, and the window asks it
// (BrowserWindow.TypeToFind).
public sealed partial class BrowserWindow
{
    private void WireKeys() => RootGrid.PreviewKeyDown += OnRootPreviewKeyDown;

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void OnRootPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Control or VirtualKey.Shift or VirtualKey.Menu
            or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.LeftShift or VirtualKey.RightShift
            or VirtualKey.LeftMenu or VirtualKey.RightMenu) return;
        if (e.Key == VirtualKey.Escape) OnFullScreenEscape();

        var gesture = new KeyGesture(e.Key.ToString(), IsDown(VirtualKey.Control), IsDown(VirtualKey.Shift), IsDown(VirtualKey.Menu));
        if (HandleTextRedoKey(gesture, FocusManager.GetFocusedElement(Content.XamlRoot) as TextBox)) { e.Handled = true; return; }
        // In an app's window, a key that means tabs or the panel stays the page's.
        if (Shortcuts.Find(gesture) is not { } command || (_app is not null && !Shortcuts.WorksInApp(command))) return;
        e.Handled = true;
        RunShortcut(command);
    }

    // A shortcut the engine keeps for itself, caught in its input window
    // (EngineZoomKeys): run on the interface thread, as PreviewKeyDown would.
    private bool OnPageShortcut(KeyGesture gesture)
    {
        if (Shortcuts.Find(gesture) is not { } command || (_app is not null && !Shortcuts.WorksInApp(command))) return false;
        DispatcherQueue.TryEnqueue(() => RunShortcut(command));
        return true;
    }

    // Redo in the browser's own text fields (the address field, the find bar's
    // box, any TextBox of the window), once for the window: Ctrl+Shift+Z redoes
    // when the box can, Ctrl+Y does nothing (RedoKey, spec rule 10). The box's
    // own Ctrl+Y would run after this tunnelling handler, so handling the key
    // here is what stops it. True when the key is taken.
    private static bool HandleTextRedoKey(KeyGesture gesture, TextBox? box)
    {
        if (box is null) return false;
        if (RedoKey.IsRefused(gesture)) return true;
        if (RedoKey.IsAccepted(gesture) && box.CanRedo)
        {
            box.Redo();
            return true;
        }
        return false;
    }

    /// <summary>Runs what a shortcut asks, as its keys do.</summary>
    public void RunShortcut(ShortcutCommand command)
    {
        switch (command)
        {
            case ShortcutCommand.NewTab: NewTab(); break;
            case ShortcutCommand.CloseTab: CloseShownTab(); break;
            case ShortcutCommand.ReopenClosedTab: ReopenClosedTab(); break;
            case ShortcutCommand.FocusAddress: FocusAddress(); break;
            case ShortcutCommand.Find: OpenFind(); break;
            case ShortcutCommand.Reload: ReloadShown(); break;
            case ShortcutCommand.Back: GoBack(); break;
            case ShortcutCommand.Forward: GoForward(); break;
            case ShortcutCommand.NextTab: CycleTab(+1); break;
            case ShortcutCommand.PreviousTab: CycleTab(-1); break;
            case ShortcutCommand.MoveTabUp: MoveShownTab(-1); break;
            case ShortcutCommand.MoveTabDown: MoveShownTab(+1); break;
            case ShortcutCommand.PrivateWindow: OpenPrivateWindow(); break;
            case ShortcutCommand.Print: PrintShown(); break;
            case ShortcutCommand.CapturePage: _ = CapturePageAsync(); break;
            case ShortcutCommand.SavePage: _ = SavePageShownAsync(); break;
            case ShortcutCommand.CopyAddress: CopyShownAddress(); break;
            case ShortcutCommand.FullScreen: ToggleFullScreen(); break;
            case ShortcutCommand.TogglePanel: TogglePanel(); break;
            case ShortcutCommand.ShowDownloads: OpenDownloads(); break;
            case ShortcutCommand.ShowHistory: OpenHistory(); break;
            case ShortcutCommand.AddBookmark: AddBookmark(); break;
            case ShortcutCommand.ShowBookmarks: OpenBookmarks(); break;
            // The same as the window's close button, so the tabs are saved and come
            // back at the next start; with no app window left the process ends.
            case ShortcutCommand.Quit: Close(); break;
            case >= ShortcutCommand.ShowItem1 and <= ShortcutCommand.ShowItem9:
                ShowItemAt(command - ShortcutCommand.ShowItem1);
                break;
            case ShortcutCommand.NextPane: MovePaneFocus(+1); break;
            case ShortcutCommand.PreviousPane: MovePaneFocus(-1); break;
            case ShortcutCommand.ReaderView: _ = ToggleReaderAsync(); break;
        }
    }

    // ── F6 and Shift+F6: the focus moves between the panes ───────────────────
    //
    // The panes, in order: the address field, the tab list, the page. The key
    // comes through the window's PreviewKeyDown, from the page as from the panel.
    private enum Pane { Address, Tabs, Page }

    // The panel is there to take the focus unless full screen hides it or a
    // narrow window keeps it closed over the page.
    private bool PanelCanTakeFocus => Nav.IsPaneVisible && !(_pane.IsOverPage && !_pane.IsOpen) && PanelRoot.ActualWidth > 0;

    private bool PaneCanTakeFocus(Pane pane) => pane switch
    {
        Pane.Address => PanelCanTakeFocus && AddressRow.Visibility == Visibility.Visible,
        Pane.Tabs => PanelCanTakeFocus && TabList.Visibility == Visibility.Visible && TabList.Items.Count > 0,
        _ => _shown?.View is not null,
    };

    // The pane that holds the focus now, none when it is on a button of the panel.
    private Pane? FocusedPane()
    {
        if (_shown?.View is { FocusState: not FocusState.Unfocused }) return Pane.Page;
        if (AddressFocused) return Pane.Address;
        DependencyObject? at = FocusManager.GetFocusedElement(Content.XamlRoot) as DependencyObject;
        while (at is not null)
        {
            if (ReferenceEquals(at, TabList)) return Pane.Tabs;
            at = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(at);
        }
        return null;
    }

    private void MovePaneFocus(int step)
    {
        using var gesture = new GestureScope(step > 0 ? BrowserGesture.NextPane : BrowserGesture.PreviousPane);
        const int Count = 3;
        // With the focus in none of the panes, F6 goes to the first and Shift+F6 to the last.
        int at = FocusedPane() is { } now ? (int)now : step > 0 ? -1 : Count;
        for (int i = 1; i <= Count; i++)
        {
            var target = (Pane)(((at + step * i) % Count + Count) % Count);
            if (!PaneCanTakeFocus(target)) continue;
            FocusPane(target);
            return;
        }
        gesture.Outcome = "refused";
    }

    private void FocusPane(Pane pane)
    {
        switch (pane)
        {
            case Pane.Address:
                AddressBox.Focus(FocusState.Programmatic);
                break;
            case Pane.Tabs:
                // The row of the shown tab, the first row when a pinned site is shown.
                var row = (_shown is { Item.IsPinned: false } ? TabList.ContainerFromItem(_shown) : null)
                    ?? TabList.ContainerFromIndex(0);
                if (row is not Microsoft.UI.Xaml.Controls.Control container || !container.Focus(FocusState.Keyboard)) TabList.Focus(FocusState.Keyboard);
                break;
            default:
                _shown?.View?.Focus(FocusState.Programmatic);
                break;
        }
    }

    // The clipboard write goes through this seam so a walk records the text
    // instead of touching the real clipboard.
    public Action<string> CopyText { get; set; } = SetClipboardText;

    private static void SetClipboardText(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
    }

    // Ctrl+Shift+C: the whole address of the shown page goes to the clipboard.
    // Nothing of the address enters the log.
    private void CopyShownAddress()
    {
        using var gesture = new GestureScope(BrowserGesture.CopyAddress);
        string source = ShownCore?.Source ?? "";
        if (source.Length == 0 || source == "about:blank")
        {
            gesture.Outcome = "refused";
            return;
        }
        try
        {
            CopyText(source);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Another app holds the clipboard open: nothing is copied, and the
            // gesture's end says so.
            gesture.Outcome = "refused";
        }
    }

    // Ctrl+P: the engine's own print dialog, the browser's kind.
    private void PrintShown()
    {
        using var gesture = new GestureScope(BrowserGesture.Print);
        if (ShownCore is not { } core)
        {
            gesture.Outcome = "refused";
            return;
        }
        core.ShowPrintUI(CoreWebView2PrintDialogKind.Browser);
    }

    // Ctrl+S and the page menu's Save page as: the engine's own save dialog for the shown page
    // (its file name and type are the engine's). A cancelled dialog is not a failure.
    private async Task SavePageShownAsync()
    {
        using var gesture = new GestureScope(BrowserGesture.SavePage);
        if (ShownCore is not { } core)
        {
            gesture.Outcome = "refused";
            return;
        }
        try
        {
            CoreWebView2SaveAsUIResult result = await core.ShowSaveAsUIAsync();
            if (result != CoreWebView2SaveAsUIResult.Success) gesture.Outcome = result.ToString().ToLowerInvariant();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            // The page is gone or the engine cannot save this kind of page.
            gesture.Outcome = "refused";
        }
    }

    private void ReopenClosedTab()
    {
        using var gesture = new GestureScope(BrowserGesture.ReopenClosedTab);
        if (_closedTabs.Pop() is not { } closed)
        {
            gesture.Outcome = "refused";
            return;
        }
        PanelItem tab = AddTab(closed.Url);
        tab.Item.Title = closed.Title;
        tab.Title = closed.Title;
    }

    // Ctrl+L, Alt+D, Ctrl+K and Ctrl+E: the field takes the focus and selects the address. The
    // field is not there in the rail, so the panel opens first.
    private void FocusAddress()
    {
        using var gesture = new GestureScope(BrowserGesture.FocusAddress);
        if (AddressRow.Visibility != Visibility.Visible)
        {
            _pane.SetOpen(true);
            DispatcherQueue.TryEnqueue(() => AddressBox.Focus(FocusState.Programmatic));
            return;
        }
        AddressBox.Focus(FocusState.Programmatic);
    }

    // Ctrl+B and the toggle button: the panel opens or folds to the rail.
    private void TogglePanel()
    {
        using var gesture = new GestureScope(BrowserGesture.PaneToggle);
        _pane.Toggle();
    }

    // Ctrl+J: the downloads flyout opens from its button, which the rail does
    // not show, so the panel opens first. The flyout logs its own gesture.
    private void OpenDownloads()
    {
        if (!_pane.IsOpen)
        {
            _pane.SetOpen(true);
            DispatcherQueue.TryEnqueue(ShowDownloads);
            return;
        }
        ShowDownloads();
    }

    // Ctrl+H: the history flyout anchors at the downloads button, so the panel
    // opens first in the rail, as for Ctrl+J.
    private void OpenHistory()
    {
        if (!_pane.IsOpen)
        {
            _pane.SetOpen(true);
            DispatcherQueue.TryEnqueue(ShowHistory);
            return;
        }
        ShowHistory();
    }

    // Ctrl+1 to Ctrl+9 show the pinned sites in their order, then the tabs that
    // follow them, as the spec says. A number past the list changes nothing.
    private void ShowItemAt(int index)
    {
        List<PanelItem> order = [.. _pinnedItems, .. _tabItems];
        bool inRange = index >= 0 && index < order.Count;
        using var gesture = new GestureScope(inRange && order[index].Item.IsPinned ? BrowserGesture.SelectPinned : BrowserGesture.SelectTab);
        if (!inRange)
        {
            gesture.Outcome = "refused";
            return;
        }
        SelectItem(order[index]);
    }

    // Ctrl+Shift+PageUp and PageDown move the shown tab one place up or down the
    // tab list, as Edge does; no wrap, and a pinned site is not in the list. The
    // list moves its line as a drag does, then the session follows the same way.
    private void MoveShownTab(int step)
    {
        if (_shown is not { Item.IsPinned: false } panel) return;
        int from = _tabItems.IndexOf(panel);
        int to = from + step;
        if (from < 0 || to < 0 || to >= _tabItems.Count) return;
        _syncing++;
        _tabItems.Move(from, to);
        _syncing--;
        FollowTabOrder([panel]);
    }

    // Ctrl+Tab and Ctrl+Shift+Tab walk the pinned sites then the tabs, as the
    // panel lists them, and wrap.
    private void CycleTab(int step)
    {
        using var gesture = new GestureScope(step > 0 ? BrowserGesture.NextTab : BrowserGesture.PreviousTab);
        List<PanelItem> order = [.. _pinnedItems, .. _tabItems];
        if (order.Count < 2 || _shown is null)
        {
            gesture.Outcome = "refused";
            return;
        }
        int at = order.IndexOf(_shown);
        SelectItem(order[((at + step) % order.Count + order.Count) % order.Count]);
    }
}
