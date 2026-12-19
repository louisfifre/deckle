using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

internal sealed class SwitchMenuItem : MenuFlyoutItem
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
        nameof(IsOn), typeof(bool), typeof(SwitchMenuItem),
        new PropertyMetadata(false, OnIsOnChanged));

    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public SwitchMenuItem()
    {
        DefaultStyleKey = typeof(SwitchMenuItem);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ApplyState();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SwitchMenuItemAutomationPeer(this);

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var item = (SwitchMenuItem)d;
        item.ApplyState();
        if (AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged)
            && FrameworkElementAutomationPeer.FromElement(item) is SwitchMenuItemAutomationPeer peer)
        {
            peer.RaiseToggleStateChanged((bool)e.OldValue, (bool)e.NewValue);
        }
    }

    private void ApplyState()
        => VisualStateManager.GoToState(this, IsOn ? "On" : "Off", useTransitions: false);
}

internal sealed class SwitchMenuItemAutomationPeer : MenuFlyoutItemAutomationPeer, IToggleProvider
{
    private readonly SwitchMenuItem _owner;

    public SwitchMenuItemAutomationPeer(SwitchMenuItem owner) : base(owner)
    {
        _owner = owner;
    }

    public ToggleState ToggleState => _owner.IsOn ? ToggleState.On : ToggleState.Off;

    public void Toggle()
        => (base.GetPatternCore(PatternInterface.Invoke) as IInvokeProvider)?.Invoke();

    protected override object GetPatternCore(PatternInterface patternInterface)
        => patternInterface == PatternInterface.Toggle ? this : base.GetPatternCore(patternInterface);

    internal void RaiseToggleStateChanged(bool oldValue, bool newValue)
        => RaisePropertyChangedEvent(
            TogglePatternIdentifiers.ToggleStateProperty,
            oldValue ? ToggleState.On : ToggleState.Off,
            newValue ? ToggleState.On : ToggleState.Off);
}
