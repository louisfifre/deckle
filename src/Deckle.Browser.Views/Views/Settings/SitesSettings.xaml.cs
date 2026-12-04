using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class SitesSettings : UserControl, ISettingsSection
{
    private BrowserSettingsContext? _context;
    private Button? _resetSmooth;
    private bool _building;

    public SitesSettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        _context = context;
        _resetSmooth = ResetWheel.Create(SmoothCard, BrowserText.Get("SitesSettings_ResetSmooth"), () => Smooth(false));
        SmoothActions.Children.Add(_resetSmooth);
        context.Settings.Changed += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        if (_context is null) return;
        _building = true;
        SmoothSwitch.IsOn = _context.Settings.SmoothScrolling;
        _building = false;
        if (_resetSmooth is not null) _resetSmooth.IsEnabled = _context.Settings.SmoothScrolling;
    }

    private void OnSmoothToggled(object sender, RoutedEventArgs e)
    {
        if (!_building) Smooth(SmoothSwitch.IsOn);
    }

    private void Smooth(bool allowed)
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.SmoothScrolling);
        _context.Settings.SmoothScrolling = allowed;
        _context.SaveSettings();
    }

    internal bool SmoothForReview(bool allowed)
    {
        if (SmoothSwitch.IsOn != allowed)
        {
            if (new ToggleSwitchAutomationPeer(SmoothSwitch).GetPattern(PatternInterface.Toggle) is not IToggleProvider toggle) return false;
            toggle.Toggle();
        }
        return SmoothSwitch.IsOn == allowed;
    }
}
