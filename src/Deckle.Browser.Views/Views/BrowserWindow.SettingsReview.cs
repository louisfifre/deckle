using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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

    public bool SettingsButtonSelectedForReview => ReferenceEquals(SettingsButton.Background, SettingsButton.Resources["SettingsSelectedBrush"]);

    /// <summary>The titles of the settings' sections, in the order they show.</summary>
    public IReadOnlyList<string> SettingsSectionTitlesForReview =>
        _settingsPage is null ? [] : [.. _settingsPage.SectionList.Select(s => s.Title)];

    /// <summary>Whether the web pages' host is hidden behind the settings.</summary>
    public bool PageHostHiddenForReview => PageHost.Visibility == Visibility.Collapsed;

    // ── The search engines ───────────────────────────────────────────────

    private SearchSettings? SearchSection => _settingsPage?.SectionList.OfType<SearchSettings>().FirstOrDefault();

    /// <summary>Types an engine into the form and presses Add. None when it was added, else why not.</summary>
    public SearchEngineProblem AddSearchEngineForReview(string name, string address) =>
        SearchSection?.AddForReview(name, address) ?? SearchEngineProblem.NameMissing;

    /// <summary>What the form says under its field, empty when nothing.</summary>
    public string SearchEngineErrorForReview => SearchSection?.AddErrorForReview ?? "";

    /// <summary>Chooses the default engine in the dropdown.</summary>
    public bool ChooseSearchEngineForReview(string name) => SearchSection?.ChooseDefaultForReview(name) ?? false;

    /// <summary>Presses the Remove button of an engine added.</summary>
    public bool RemoveSearchEngineForReview(string name) => SearchSection?.RemoveForReview(name) ?? false;

    /// <summary>The engines the cards and the dropdown show, and the one selected.</summary>
    public (IReadOnlyList<string> Cards, IReadOnlyList<string> Choices, string? Selected) SearchEnginesShownForReview =>
        SearchSection?.ShownForReview ?? ([], [], null);

    /// <summary>The address the address field builds for the words typed: what pressing Enter would open
    /// (null when the text is empty). The text is typed into the field as the walk types it.</summary>
    public Uri? AddressForReview(string typed) => AddressInput.Resolve(typed, _engines);

    // ── The history ──────────────────────────────────────────────────────

    private HistorySettings? HistorySection => _settingsPage?.SectionList.OfType<HistorySettings>().FirstOrDefault();

    /// <summary>Flips "Keep history" through its switch's own automation peer.</summary>
    public bool KeepHistoryForReview(bool keep) => HistorySection?.KeepForReview(keep) ?? false;

    /// <summary>Whether history is being kept, as the settings hold it.</summary>
    public bool HistoryKeptForReview => _settings.KeepHistory;

    /// <summary>What a confirmed "Clear history" does, without the dialog. Refused unless the window's data
    /// is the self-check's own: the walk must never delete a person's history.</summary>
    public bool ClearHistoryForReview(string selfCheckRoot)
    {
        if (!IsUnderForReview(_historyPath, selfCheckRoot) || HistorySection is not { } section) return false;
        section.ClearForReview();
        return true;
    }

    /// <summary>Whether the clear said it was done in place.</summary>
    public bool HistoryClearedShownForReview => HistorySection?.ClearedShownForReview ?? false;

    private static bool IsUnderForReview(string path, string root) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    // ── Tracking protection and the cookies ──────────────────────────────

    private PrivacySettings? PrivacySection => _settingsPage?.SectionList.OfType<PrivacySettings>().FirstOrDefault();

    /// <summary>Flips tracking protection through its switch's own automation peer.</summary>
    public bool TrackingProtectionForReview(bool on) => PrivacySection?.TrackingForReview(on) ?? false;

    /// <summary>The level the engine's profile holds now (null while no web view exists).</summary>
    public string? TrackingLevelForReview =>
        _byId.Values.Select(p => p.View?.CoreWebView2).FirstOrDefault(c => c is not null)?.Profile.PreferredTrackingPreventionLevel.ToString();

    /// <summary>What a confirmed "Delete cookies" does, without the dialog; refused unless the window's data
    /// is the self-check's own, as for the history.</summary>
    public async Task<bool> DeleteCookiesForReviewAsync(string selfCheckRoot) =>
        IsUnderForReview(_historyPath, selfCheckRoot) && PrivacySection is { } section && await section.DeleteCookiesForReview();

    /// <summary>What the settings say in place about the cookies.</summary>
    public string CookiesNoteForReview => PrivacySection?.CookiesNoteForReview ?? "";

    private PermissionsSettings? PermissionsSection => _settingsPage?.SectionList.OfType<PermissionsSettings>().FirstOrDefault();

    private ShortcutsSettings? ShortcutsSection => _settingsPage?.SectionList.OfType<ShortcutsSettings>().FirstOrDefault();

    public IReadOnlyDictionary<PermissionKind, int> PermissionTilesForReview =>
        PermissionsSection?.TilesForReview ?? new Dictionary<PermissionKind, int>();

    public bool PermissionSiteShownForReview(PermissionKind kind, string site) => PermissionsSection?.ShowsSiteForReview(kind, site) ?? false;

    public bool PermissionsEmptyShownForReview => PermissionsSection?.EmptyForReview ?? false;

    public bool RemovePermissionForReview(PermissionKind kind, string site) => PermissionsSection?.RemoveForReview(kind, site) ?? false;

    public IReadOnlyList<string> SiteSettingsPermissionLinesForReview =>
        [.. SiteSettingsPanel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<TextBlock>()).Select(t => t.Text)];

    public IReadOnlyList<(string Group, string Action, IReadOnlyList<string> Chords)> ShortcutsShownForReview =>
        ShortcutsSection?.ShownForReview ?? [];

    private AppsSettings? AppsSection => _settingsPage?.SectionList.OfType<AppsSettings>().FirstOrDefault();

    public IReadOnlyList<(string Name, string Domain, bool HasIcon)> AppTilesForReview => AppsSection?.ShownForReview ?? [];

    public bool AppsEmptyShownForReview => AppsSection?.EmptyForReview ?? false;

    public string AppNameErrorForReview(string name) => AppsSection?.NameErrorForReview(name) ?? "";

    public bool RenameAppForReview(string name, string typed) => ProgramsFolderForReview is not null && (AppsSection?.RenameForReview(name, typed) ?? false);

    public bool OpenAppForReview(string name) => AppsSection?.OpenForReview(name) ?? false;

    public bool RemoveAppForReview(string name) => ProgramsFolderForReview is not null && (AppsSection?.RemoveForReview(name) ?? false);

    private SitesSettings? SitesSection => _settingsPage?.SectionList.OfType<SitesSettings>().FirstOrDefault();

    public async Task<bool> SmoothScrollingForReviewAsync(bool allowed)
    {
        bool flipped = SitesSection?.SmoothForReview(allowed) ?? false;
        await ScrollRulesAppliedForReview();
        return flipped;
    }
}
