using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace Deckle.Settings;

public sealed partial class SettingsWindow
{
    private void InstallFocusDismiss()
    {
        RootGrid.PointerPressed += OnRootPointerPressedOutsideField;
    }

    private void OnRootPointerPressedOutsideField(object sender, PointerRoutedEventArgs e)
    {
        if (Content.XamlRoot is null) return;
        if (FocusManager.GetFocusedElement(Content.XamlRoot) is not DependencyObject focused) return;
        if (ReferenceEquals(focused, PageFrame) || !IsWithin(focused, PageFrame)) return;

        PageFrame.Focus(FocusState.Programmatic);
    }
}
