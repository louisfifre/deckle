using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Deckle.Folders;

namespace Deckle.Folders.Views;

// How a click opens an item, the same in every tool that lists items (spec,
// "Moving among folders" 7 and 8): pointing shows only the pointer-over
// effect; with Windows set to "Single-click to open an item" a plain click
// opens; otherwise a double-click or Enter opens and a click selects. The
// files, the map and the sizes tools ask here, so they cannot drift apart.
// "Point to select", which Windows pairs with the single click and which
// selects on hover, is not built: WinUI has no native hover-select, and the
// spec asks only for the open.
internal static class ClickToOpen
{
    // The click mode Windows is set to; forced is the self-check's way to see
    // the single click without changing the machine's setting.
    public static bool IsSingleClick(bool? forced = null) => forced ?? ClickSetting.IsSingleClick();

    // True when a click on source, inside items, is a plain click that opens:
    // Windows is set to one click, neither Ctrl nor Shift is down (they keep
    // selecting), and the click is not on a button of the row. The self-check
    // names the row itself and its click is plain by construction: it passes
    // readKeyboard false, so a Ctrl or Shift held on the machine meanwhile
    // cannot turn it into a selection.
    public static bool OpensOnTap(bool singleClick, DependencyObject? source, DependencyObject items, bool readKeyboard = true) =>
        singleClick && (!readKeyboard || (!IsDown(VirtualKey.Control) && !IsDown(VirtualKey.Shift))) && !IsInButton(source, items);

    public static bool IsDown(VirtualKey key) =>
        Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    public static bool IsInButton(DependencyObject? element, DependencyObject stop)
    {
        for (DependencyObject? e = element; e is not null && !ReferenceEquals(e, stop); e = VisualTreeHelper.GetParent(e))
        {
            if (e is ButtonBase) return true;
        }
        return false;
    }
}
