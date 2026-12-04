using Microsoft.UI.Xaml;

namespace Deckle.Browser.Views;

// ─── Browser window: what the settings' walk presses and reads ───────────────
//
// As BrowserWindow.Gestures: a button is invoked through its own automation
// peer; what no peer can do is said at the method. No key is sent.
public sealed partial class BrowserWindow
{
    /// <summary>Presses the foot's settings button through its own automation peer. False when it offers none.</summary>
    public bool OpenSettingsForReview() => InvokeByAutomation(SettingsButton);

    /// <summary>Whether the settings show in the page card now.</summary>
    public bool SettingsShownForReview => _settingsShown;

    /// <summary>Whether the settings button draws as selected (it has a fill of its own).</summary>
    public bool SettingsButtonSelectedForReview => SettingsButton.Background is not null;

    /// <summary>The titles of the settings' sections, in the order they show.</summary>
    public IReadOnlyList<string> SettingsSectionTitlesForReview =>
        _settingsPage is null ? [] : [.. _settingsPage.SectionList.Select(s => s.Title)];

    /// <summary>Whether the web pages' host is hidden behind the settings.</summary>
    public bool PageHostHiddenForReview => PageHost.Visibility == Visibility.Collapsed;
}
