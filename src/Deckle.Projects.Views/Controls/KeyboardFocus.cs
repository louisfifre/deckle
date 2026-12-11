using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Projects.Views;

internal static class KeyboardFocus
{
    public static void HandToOwner(DependencyObject element)
    {
        for (DependencyObject? e = VisualTreeHelper.GetParent(element); e is not null; e = VisualTreeHelper.GetParent(e))
        {
            if (e is Control { IsTabStop: true, IsEnabled: true } owner)
            {
                owner.Focus(FocusState.Programmatic);
                return;
            }
        }
    }
}
