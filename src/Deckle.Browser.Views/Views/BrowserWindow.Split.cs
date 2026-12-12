using Deckle.Browser;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private double _splitRatio = SplitRatio.Default;
    private bool _draggingSplit;

    private PanelItem? SplitRight =>
        _beside is null || _shown is null || _splitLeft is null ? null : _splitLeft == _shown ? _beside : _shown;

    private PanelItem? SplitPartnerOf(PanelItem panel) =>
        _beside is null || _shown is null ? null : panel == _shown ? _beside : panel == _beside ? _shown : null;

    private void ShowBeside(PanelItem panel)
    {
        if (_shown is not { } shown || panel == shown || panel == _beside) return;
        using var gesture = new GestureScope(BrowserGesture.ShowBeside);
        PanelItem? replaced = _beside;
        _beside = panel;
        _splitLeft = shown;
        _splitRatio = SplitRatio.Default;
        if (replaced is not null) HideView(replaced);
        ShowView(panel);
        SyncSelectionUi();
        LayoutSplit();
    }

    private void CloseSplit()
    {
        if (_beside is null) return;
        using var gesture = new GestureScope(BrowserGesture.CloseSplit);
        EndSplit();
        SyncSelectionUi();
        LayoutSplit();
    }

    private void EndSplit()
    {
        if (_beside is not { } beside) return;
        _beside = null;
        _splitLeft = null;
        HideView(beside);
    }

    private PanelItem? DissolveSplitOf(PanelItem panel)
    {
        PanelItem? partner = SplitPartnerOf(panel);
        if (partner is null) return null;
        _beside = null;
        _splitLeft = null;
        return partner;
    }

    private void HideView(PanelItem panel)
    {
        if (panel.View is not { } view) return;
        view.Visibility = Visibility.Collapsed;
        _ = SuspendIfIdleAsync(panel);
    }

    private void LayoutSplit()
    {
        PanelItem? left = _beside is null ? null : _splitLeft;
        PanelItem? right = SplitRight;
        bool split = left is not null && right is not null;
        SplitLeftColumn.Width = new GridLength(split ? _splitRatio : 1, GridUnitType.Star);
        SplitRightColumn.Width = new GridLength(split ? 1 - _splitRatio : 0, GridUnitType.Star);
        SplitDivider.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
        foreach (PanelItem panel in AllItems)
        {
            if (panel.View is not { } view) continue;
            Grid.SetColumn(view, split && panel == right ? 2 : 0);
            Grid.SetColumnSpan(view, split ? 1 : 3);
        }
        ActivePageLine.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(ActivePageLine, split && _shown == right ? 2 : 0);
        Grid.SetColumnSpan(ActivePageLine, split ? 1 : 3);
    }

    private void OnPageGotFocus(PanelItem panel)
    {
        if (_beside != panel) return;
        using var gesture = new GestureScope(BrowserGesture.FocusSplitPage);
        SelectItem(panel);
    }

    private void OnShowBesideClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is PanelItem panel) ShowBeside(panel);
    }

    private void OnCloseSplitClick(object sender, RoutedEventArgs e) => CloseSplit();

    private void OnSplitDividerPressed(object sender, PointerRoutedEventArgs e)
    {
        SplitDivider.Focus(FocusState.Pointer);
        if (!SplitDivider.CapturePointer(e.Pointer)) return;
        _draggingSplit = true;
        e.Handled = true;
    }

    private void OnSplitDividerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_draggingSplit) return;
        double bar = SplitDivider.ActualWidth;
        SetSplitRatio(SplitRatio.FromDrag(e.GetCurrentPoint(PageHost).Position.X - bar / 2, PageHost.ActualWidth - bar));
        e.Handled = true;
    }

    private void OnSplitDividerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_draggingSplit) return;
        SplitDivider.ReleasePointerCapture(e.Pointer);
        _draggingSplit = false;
        e.Handled = true;
    }

    private void OnSplitDividerCaptureLost(object sender, PointerRoutedEventArgs e) => _draggingSplit = false;

    private void OnSplitDividerKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (MoveSplitDivider(e.Key)) e.Handled = true;
    }

    private bool MoveSplitDivider(VirtualKey key)
    {
        double ratio = key switch
        {
            VirtualKey.Left => SplitRatio.Nudge(_splitRatio, -1),
            VirtualKey.Right => SplitRatio.Nudge(_splitRatio, 1),
            VirtualKey.Home => SplitRatio.Default,
            _ => double.NaN,
        };
        if (double.IsNaN(ratio)) return false;
        using var gesture = new GestureScope(BrowserGesture.ResizeSplit);
        SetSplitRatio(ratio);
        return true;
    }

    private void SetSplitRatio(double ratio)
    {
        _splitRatio = SplitRatio.Clamp(ratio);
        LayoutSplit();
    }

    public bool ShowBesideForReview(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || _shown is null || panel == _shown) return false;
        ShowBeside(panel);
        return _beside == panel;
    }

    public bool CloseSplitForReview()
    {
        bool was = _beside is not null;
        CloseSplit();
        return was;
    }

    public bool MoveSplitDividerForReview(VirtualKey key) => MoveSplitDivider(key);

    public bool FocusSplitDividerForReview() => SplitDivider.Focus(FocusState.Keyboard);

    public async Task<bool> FocusSplitPageForReviewAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View is not { } view) return false;
        view.Focus(FocusState.Programmatic);
        await Task.Delay(300);
        if (_shown != panel) OnPageGotFocus(panel);
        return _shown == panel;
    }

    public sealed record ReviewSplit(
        bool Active, Guid? Left, Guid? Right, double Ratio,
        double LeftWidth, double RightWidth, double DividerWidth, double HostWidth,
        bool LeftVisible, bool RightVisible, bool DividerFocusable, bool LineShown);

    public ReviewSplit SplitForReview()
    {
        PanelItem? left = _beside is null ? null : _splitLeft;
        PanelItem? right = SplitRight;
        return new ReviewSplit(
            left is not null && right is not null,
            left?.Item.Id, right?.Item.Id, _splitRatio,
            left?.View?.ActualWidth ?? 0, right?.View?.ActualWidth ?? 0,
            SplitDivider.Visibility == Visibility.Visible ? SplitDivider.ActualWidth : 0, PageHost.ActualWidth,
            left?.View?.Visibility == Visibility.Visible, right?.View?.Visibility == Visibility.Visible,
            SplitDivider.IsTabStop && SplitDivider.Visibility == Visibility.Visible,
            ActivePageLine.Visibility == Visibility.Visible);
    }

    public bool ShownIsForReview(Guid id) => _shown?.Item.Id == id;
}
