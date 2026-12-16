using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Deckle.Folders;

namespace Deckle.Folders.Views;

internal static class ClickToOpen
{
    public static bool IsSingleClick(bool? forced = null) => forced ?? ClickSetting.IsSingleClick();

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
