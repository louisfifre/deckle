using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// ─── Settings: the history ───────────────────────────────────────────────────
//
// "Keep history" is the switch of BrowserSettings; off, no new visit is kept and
// the address field's suggestions stop growing (the window sets History.IsRecording).
// "Clear history" is a command, and an action hard to undo: it asks first
// (the shared confirmation gate, the safe button by default), then empties the
// history and its file, and says so in place. Nothing a person visited enters
// the log: the gestures are names.
public sealed partial class HistorySettings : UserControl, ISettingsSection
{
    private BrowserSettingsContext? _context;
    private Button? _resetKeep;
    private bool _building;

    public HistorySettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        _context = context;
        _resetKeep = ResetWheel.Create(KeepCard, BrowserText.Get("HistorySettings_ResetKeep"), () => Keep(true));
        KeepActions.Children.Add(_resetKeep);
        context.Settings.Changed += (_, _) => Refresh();
        context.History.Changed += (_, _) =>
        {
            if (context.History.Count > 0) ClearedNote.Visibility = Visibility.Collapsed;
        };
        Refresh();
    }

    private void Refresh()
    {
        if (_context is null) return;
        _building = true;
        KeepSwitch.IsOn = _context.Settings.KeepHistory;
        _building = false;
        if (_resetKeep is not null) _resetKeep.IsEnabled = !_context.Settings.KeepHistory;
    }

    private void OnKeepToggled(object sender, RoutedEventArgs e)
    {
        if (!_building) Keep(KeepSwitch.IsOn);
    }

    private void Keep(bool keep)
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.HistoryKeep);
        _context.Settings.KeepHistory = keep;
        _context.SaveSettings();
    }

    // The gate first; its verb is the one deleting, and Cancel is the default.
    private async void OnClearClick(object sender, RoutedEventArgs e)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            XamlRoot,
            new ConfirmationRequest(
                BrowserText.Get("HistorySettings_ClearTitle"),
                BrowserText.Get("HistorySettings_ClearBody"),
                BrowserText.Get("HistorySettings_ClearVerb"),
                IsDestructive: true));
        if (confirmed) Clear();
    }

    private void Clear()
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.HistoryClear);
        _context.History.Clear();
        _context.SaveHistory();
        ClearedNote.Visibility = Visibility.Visible;
    }

    // ── What the walk presses and reads ──────────────────────────────────────

    /// <summary>Flips the switch through its own automation peer when it is not at the state asked.</summary>
    internal bool KeepForReview(bool keep)
    {
        if (KeepSwitch.IsOn != keep)
        {
            if (new ToggleSwitchAutomationPeer(KeepSwitch).GetPattern(PatternInterface.Toggle) is not IToggleProvider toggle) return false;
            toggle.Toggle();
        }
        return KeepSwitch.IsOn == keep;
    }

    /// <summary>What the confirmed Clear does, without the dialog: the walk's data root is the self-check's own.</summary>
    internal void ClearForReview() => Clear();

    /// <summary>Whether the clear says it is done in place.</summary>
    internal bool ClearedShownForReview => ClearedNote.Visibility == Visibility.Visible;
}
