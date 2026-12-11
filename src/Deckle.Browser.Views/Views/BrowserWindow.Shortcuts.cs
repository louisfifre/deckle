using Microsoft.UI.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Deckle.Browser.Views;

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
        if (Shortcuts.Find(gesture) is not { } command || (_app is not null && !Shortcuts.WorksInApp(command))) return;
        e.Handled = true;
        RunShortcut(command);
    }

    private bool OnPageShortcut(KeyGesture gesture)
    {
        if (Shortcuts.Find(gesture) is not { } command || (_app is not null && !Shortcuts.WorksInApp(command))) return false;
        DispatcherQueue.TryEnqueue(() => RunShortcut(command));
        return true;
    }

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
            case ShortcutCommand.Quit: Close(); break;
            case >= ShortcutCommand.ShowItem1 and <= ShortcutCommand.ShowItem9:
                ShowItemAt(command - ShortcutCommand.ShowItem1);
                break;
            case ShortcutCommand.NextPane: MovePaneFocus(+1); break;
            case ShortcutCommand.PreviousPane: MovePaneFocus(-1); break;
            case ShortcutCommand.ReaderView: _ = ToggleReaderAsync(); break;
        }
    }

    private enum Pane { Address, Tabs, Page }

    private bool PanelCanTakeFocus => Nav.IsPaneVisible && !(_pane.IsOverPage && !_pane.IsOpen) && PanelRoot.ActualWidth > 0;

    private bool PaneCanTakeFocus(Pane pane) => pane switch
    {
        Pane.Address => PanelCanTakeFocus && AddressRow.Visibility == Visibility.Visible,
        Pane.Tabs => PanelCanTakeFocus && TabList.Visibility == Visibility.Visible && TabList.Items.Count > 0,
        _ => _shown?.View is not null,
    };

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
                var row = (_shown is { Item.IsPinned: false } ? TabList.ContainerFromItem(_shown) : null)
                    ?? TabList.ContainerFromIndex(0);
                if (row is not Microsoft.UI.Xaml.Controls.Control container || !container.Focus(FocusState.Keyboard)) TabList.Focus(FocusState.Keyboard);
                break;
            default:
                _shown?.View?.Focus(FocusState.Programmatic);
                break;
        }
    }

    public Action<string> CopyText { get; set; } = SetClipboardText;

    private static void SetClipboardText(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
    }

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
            gesture.Outcome = "refused";
        }
    }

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

    private void TogglePanel()
    {
        using var gesture = new GestureScope(BrowserGesture.PaneToggle);
        _pane.Toggle();
    }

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
