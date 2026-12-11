using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Catalog;

public static class InfoBarLayout
{
    public static readonly DependencyProperty CollapseWhenClosedProperty = DependencyProperty.RegisterAttached(
        "CollapseWhenClosed", typeof(bool), typeof(InfoBarLayout),
        new PropertyMetadata(false, OnCollapseWhenClosedChanged));

    public static bool GetCollapseWhenClosed(DependencyObject element)
        => (bool)element.GetValue(CollapseWhenClosedProperty);

    public static void SetCollapseWhenClosed(DependencyObject element, bool value)
        => element.SetValue(CollapseWhenClosedProperty, value);

    private static void OnCollapseWhenClosedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not InfoBar bar || !(bool)e.NewValue) return;
        Follow(bar);
        bar.RegisterPropertyChangedCallback(InfoBar.IsOpenProperty, (_, _) => Follow(bar));
    }

    private static void Follow(InfoBar bar)
        => bar.Visibility = bar.IsOpen ? Visibility.Visible : Visibility.Collapsed;
}
