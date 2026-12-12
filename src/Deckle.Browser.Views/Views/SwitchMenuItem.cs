// SwitchMenuItem — a menu item with an on/off pill at its right edge.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// ─── Switch menu item ─────────────────────────────────────────────────────────
//
// The row of a setting the page menu switches (a video's Loop and Show
// controls): a MenuFlyoutItem whose template adds a small on/off pill to the
// right of the label (Themes/Generic.xaml), as the notification-area menu does
// for its modules (TraySwitchMenuItem, Deckle.Shell.TrayMenu; Louis, 2026-05
// and 2026-10-14: "j'aimais bien le toggle"). A ToggleMenuFlyoutItem would
// reserve a check column that shifts every other label of the menu.
//
// Kept here, not referenced from the tray's project: that project is the
// notification-area host, which the browser does not otherwise depend on (the
// Folders views keep their own RadioChoiceMenuItem for the same reason). The
// template and the behaviour are the same.
//
// A click does not flip IsOn: the window reads the page's state each time the
// menu opens, and the click only changes the page. The state is a dependency
// property so the window can set it before the first open, when the template
// is not applied yet: OnApplyTemplate replays it once the visual states exist.
internal sealed class SwitchMenuItem : MenuFlyoutItem
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
        nameof(IsOn), typeof(bool), typeof(SwitchMenuItem),
        new PropertyMetadata(false, OnIsOnChanged));

    /// <summary>The state the pill shows. Set before each open.</summary>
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

    // No transition: the menu opens without animation, the pill appears in its state.
    private void ApplyState()
        => VisualStateManager.GoToState(this, IsOn ? "On" : "Off", useTransitions: false);
}

// The peer of a switch row: the item's own Invoke, plus the Toggle pattern so a
// screen reader hears whether the setting is on.
internal sealed class SwitchMenuItemAutomationPeer : MenuFlyoutItemAutomationPeer, IToggleProvider
{
    private readonly SwitchMenuItem _owner;

    public SwitchMenuItemAutomationPeer(SwitchMenuItem owner) : base(owner)
    {
        _owner = owner;
    }

    public ToggleState ToggleState => _owner.IsOn ? ToggleState.On : ToggleState.Off;

    // Toggling the row is a click on it.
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
