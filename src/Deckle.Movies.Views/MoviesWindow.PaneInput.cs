using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Movies.Views;

// The pane's input, heard once for all its items: the pointer over an item, or
// the keyboard on it or on its button, shows the "..." button; the pane
// opening shows the slots and closing hides them, after NavigationView's own
// change is done.
public sealed partial class MoviesWindow
{
    // Hooked from the first sync, which the constructor runs once the controls exist.
    private void HookPaneInputOnce()
    {
        if (_paneHooked) return;
        _paneHooked = true;
        FocusManager.GotFocus += OnFocusMoved;
        Closed += (_, _) => FocusManager.GotFocus -= OnFocusMoved;
        // Handled too: an item handles the pointer it is pressed with.
        Nav.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPanePointerMoved), true);
        Nav.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(OnPanePointerLeft), true);
        Nav.PaneOpening += (_, _) => OnPaneTransition();
        Nav.PaneClosing += (_, _) => OnPaneTransition();
    }

    // NavigationView's own change is done once the dispatcher gets to this.
    private void OnPaneTransition()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            foreach (FolderItem item in _placedItems) item.SetPaneOpen(Nav.IsPaneOpen);
        });
    }

    private void OnPanePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        Windows.Foundation.Point at = e.GetCurrentPoint(null).Position;
        foreach (FolderItem item in _placedItems)
            item.SetPointerOver(Nav.IsPaneOpen && Covers(item.Region, at));
    }

    private void OnPanePointerLeft(object sender, PointerRoutedEventArgs e)
    {
        foreach (FolderItem item in _placedItems) item.SetPointerOver(false);
    }

    private static bool Covers(FrameworkElement element, Windows.Foundation.Point at)
    {
        if (element.XamlRoot is null || element.ActualWidth == 0) return false;
        Windows.Foundation.Rect bounds = element.TransformToVisual(null)
            .TransformBounds(new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
        return bounds.Contains(at);
    }

    private void OnFocusMoved(object? sender, FocusManagerGotFocusEventArgs args)
    {
        if (args.NewFocusedElement is not UIElement focused || !ReferenceEquals(focused.XamlRoot, Content?.XamlRoot)) return;
        bool keyboard = focused.FocusState == FocusState.Keyboard;
        foreach (FolderItem item in _placedItems)
            item.SetKeyboardFocus(keyboard && IsInside(focused, item.Region));
    }

    private static bool IsInside(DependencyObject element, DependencyObject ancestor)
    {
        for (DependencyObject? e = element; e is not null; e = VisualTreeHelper.GetParent(e))
            if (ReferenceEquals(e, ancestor)) return true;
        return false;
    }
}
