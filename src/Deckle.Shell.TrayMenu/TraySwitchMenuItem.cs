using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.TrayMenu;

public sealed class TraySwitchMenuItem : MenuFlyoutItem
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
        nameof(IsOn), typeof(bool), typeof(TraySwitchMenuItem),
        new PropertyMetadata(false, OnIsOnChanged));

    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public TraySwitchMenuItem()
    {
        DefaultStyleKey = typeof(TraySwitchMenuItem);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ApplyState();
    }

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((TraySwitchMenuItem)d).ApplyState();

    private void ApplyState()
        => VisualStateManager.GoToState(this, IsOn ? "On" : "Off", useTransitions: false);
}
