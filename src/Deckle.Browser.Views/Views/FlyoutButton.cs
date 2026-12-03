using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Deckle.Browser.Views;

/// <summary>A button that opens its Flyout, whose state a screen reader can
/// read: collapsed, or expanded while the flyout shows. WinUI's own button
/// peer offers no expand-collapse pattern, so Narrator could not tell that the
/// button opens anything nor whether it is open.</summary>
public sealed partial class FlyoutButton : Button
{
    public FlyoutButton()
    {
        DefaultStyleKey = typeof(Button);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FlyoutButtonAutomationPeer(this);

    private sealed partial class FlyoutButtonAutomationPeer : ButtonAutomationPeer, IExpandCollapseProvider
    {
        private readonly FlyoutButton _owner;
        private FlyoutBase? _watched;

        public FlyoutButtonAutomationPeer(FlyoutButton owner) : base(owner)
        {
            _owner = owner;
        }

        protected override object GetPatternCore(PatternInterface patternInterface)
        {
            if (patternInterface == PatternInterface.ExpandCollapse && _owner.Flyout is { } flyout)
            {
                Watch(flyout);
                return this;
            }
            return base.GetPatternCore(patternInterface);
        }

        public ExpandCollapseState ExpandCollapseState =>
            _owner.Flyout?.IsOpen == true ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed;

        public void Expand() => _owner.Flyout?.ShowAt(_owner);

        public void Collapse() => _owner.Flyout?.Hide();

        // The state change is told to a listening client as the flyout opens and closes.
        private void Watch(FlyoutBase flyout)
        {
            if (ReferenceEquals(_watched, flyout)) return;
            _watched = flyout;
            flyout.Opened += (_, _) => RaiseState(ExpandCollapseState.Collapsed, ExpandCollapseState.Expanded);
            flyout.Closed += (_, _) => RaiseState(ExpandCollapseState.Expanded, ExpandCollapseState.Collapsed);
        }

        private void RaiseState(ExpandCollapseState before, ExpandCollapseState after) =>
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, before, after);
    }
}
