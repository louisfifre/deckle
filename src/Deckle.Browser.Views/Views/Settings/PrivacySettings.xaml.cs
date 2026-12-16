using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class PrivacySettings : UserControl, ISettingsSection
{
    private BrowserSettingsContext? _context;
    private Button? _resetTracking;
    private bool _building;

    public PrivacySettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        _context = context;
        _resetTracking = ResetWheel.Create(TrackingCard, BrowserText.Get("PrivacySettings_ResetTracking"), () => Track(true));
        TrackingActions.Children.Add(_resetTracking);
        context.Settings.Changed += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        if (_context is null) return;
        _building = true;
        TrackingSwitch.IsOn = _context.Settings.StrictTracking;
        _building = false;
        if (_resetTracking is not null) _resetTracking.IsEnabled = !_context.Settings.StrictTracking;
    }

    private void OnTrackingToggled(object sender, RoutedEventArgs e)
    {
        if (!_building) Track(TrackingSwitch.IsOn);
    }

    private void Track(bool strict)
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.TrackingProtection);
        _context.Settings.StrictTracking = strict;
        _context.SaveSettings();
    }

    private async void OnCookiesClick(object sender, RoutedEventArgs e)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            XamlRoot,
            new ConfirmationRequest(
                BrowserText.Get("PrivacySettings_CookiesTitle"),
                BrowserText.Get("PrivacySettings_CookiesBody"),
                BrowserText.Get("PrivacySettings_CookiesVerb"),
                IsDestructive: true));
        if (confirmed) await DeleteCookiesAsync();
    }

    private async Task<bool> DeleteCookiesAsync()
    {
        if (_context is null) return false;
        using var gesture = new GestureScope(BrowserGesture.CookiesDelete);
        bool deleted = await _context.DeleteCookies();
        if (!deleted) gesture.Outcome = "failed";
        CookiesNote.Text = BrowserText.Get(deleted ? "PrivacySettings_CookiesDeleted" : "PrivacySettings_CookiesFailed");
        CookiesNote.Visibility = Visibility.Visible;
        return deleted;
    }

    internal bool TrackingForReview(bool strict)
    {
        if (TrackingSwitch.IsOn != strict)
        {
            if (new ToggleSwitchAutomationPeer(TrackingSwitch).GetPattern(PatternInterface.Toggle) is not IToggleProvider toggle) return false;
            toggle.Toggle();
        }
        return TrackingSwitch.IsOn == strict;
    }

    internal Task<bool> DeleteCookiesForReview() => DeleteCookiesAsync();

    internal string CookiesNoteForReview => CookiesNote.Visibility == Visibility.Visible ? CookiesNote.Text : "";
}
