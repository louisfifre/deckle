using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed class RadioChoiceMenuItem : MenuFlyoutItem
{
    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked), typeof(bool), typeof(RadioChoiceMenuItem),
        new PropertyMetadata(false, OnIsCheckedChanged));

    public bool IsChecked
    {
        get => (bool)GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public RadioChoiceMenuItem()
    {
        DefaultStyleKey = typeof(RadioChoiceMenuItem);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ApplyState();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RadioChoiceMenuItemAutomationPeer(this);

    private static void OnIsCheckedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var item = (RadioChoiceMenuItem)d;
        item.ApplyState();
        if (AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged)
            && FrameworkElementAutomationPeer.FromElement(item) is RadioChoiceMenuItemAutomationPeer peer)
        {
            peer.RaiseToggleStateChanged((bool)e.OldValue, (bool)e.NewValue);
        }
    }

    private void ApplyState()
        => VisualStateManager.GoToState(this, IsChecked ? "Checked" : "Unchecked", useTransitions: false);
}

internal sealed class RadioChoiceMenuItemAutomationPeer : MenuFlyoutItemAutomationPeer, IToggleProvider
{
    private readonly RadioChoiceMenuItem _owner;

    public RadioChoiceMenuItemAutomationPeer(RadioChoiceMenuItem owner) : base(owner)
    {
        _owner = owner;
    }

    public ToggleState ToggleState => _owner.IsChecked ? ToggleState.On : ToggleState.Off;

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
