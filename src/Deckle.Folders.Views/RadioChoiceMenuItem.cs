// RadioChoiceMenuItem — a menu item with a small radio at its right edge.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

// ─── Radio choice menu item ───────────────────────────────────────────────────
//
// A MenuFlyoutItem whose template adds a small radio to the right of the label
// (Themes/Generic.xaml). It is the row of the "Group" submenu of a folder, in
// place of RadioMenuFlyoutItem: that control reserves a check column in the
// presenter, which shifts every label of the submenu to the right behind an
// empty gap. The radio sits on the far side of the label, pushes nothing, and
// faces each line the way the toggles of the notification-area menu do
// (TraySwitchMenuItem; Louis, 2026-12-02).
//
// Hand-drawn radio, not a native RadioButton: the control is built for a
// larger cell and cannot be centered in a menu row. Its brushes are the
// RadioButton theme resources, so it follows light, dark, contrast and accent.
//
// A click does not change IsChecked: the window rebuilds the menu each time it
// opens, and the click only moves the folder. The state is a dependency
// property so the host can set it before the first open, when the template is
// not applied yet: OnApplyTemplate replays it once the visual states exist.

internal sealed class RadioChoiceMenuItem : MenuFlyoutItem
{
    public static readonly DependencyProperty IsCheckedProperty = DependencyProperty.Register(
        nameof(IsChecked), typeof(bool), typeof(RadioChoiceMenuItem),
        new PropertyMetadata(false, OnIsCheckedChanged));

    /// <summary>The choice the radio shows as selected. Set before each open.</summary>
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

    // No transition: the menu opens and closes without animation, the radio
    // appears in its state.
    private void ApplyState()
        => VisualStateManager.GoToState(this, IsChecked ? "Checked" : "Unchecked", useTransitions: false);
}

// The peer of a radio choice: the item's own Invoke, plus the Toggle pattern so
// a screen reader hears whether the choice is the current one.
internal sealed class RadioChoiceMenuItemAutomationPeer : MenuFlyoutItemAutomationPeer, IToggleProvider
{
    private readonly RadioChoiceMenuItem _owner;

    public RadioChoiceMenuItemAutomationPeer(RadioChoiceMenuItem owner) : base(owner)
    {
        _owner = owner;
    }

    public ToggleState ToggleState => _owner.IsChecked ? ToggleState.On : ToggleState.Off;

    // Toggling a choice is choosing it: the same as a click on the row.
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
