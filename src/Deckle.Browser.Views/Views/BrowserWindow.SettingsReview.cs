using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    public bool OpenSettingsForReview() => InvokeByAutomation(SettingsButton);

    public bool SettingsShownForReview => _settingsShown;

    public bool SettingsButtonSelectedForReview => ReferenceEquals(SettingsButton.Background, SettingsButton.Resources["SettingsSelectedBrush"]);

    public IReadOnlyList<string> SettingsSectionTitlesForReview =>
        _settingsPage is null ? [] : [.. _settingsPage.SectionList.Select(s => s.Title)];

    public bool PageHostHiddenForReview => PageHost.Visibility == Visibility.Collapsed;

    private SearchSettings? SearchSection => _settingsPage?.SectionList.OfType<SearchSettings>().FirstOrDefault();

    public SearchEngineProblem AddSearchEngineForReview(string name, string address) =>
        SearchSection?.AddForReview(name, address) ?? SearchEngineProblem.NameMissing;

    public string SearchEngineErrorForReview => SearchSection?.AddErrorForReview ?? "";

    public bool ChooseSearchEngineForReview(string name) => SearchSection?.ChooseDefaultForReview(name) ?? false;

    public bool RemoveSearchEngineForReview(string name) => SearchSection?.RemoveForReview(name) ?? false;

    public (IReadOnlyList<string> Cards, IReadOnlyList<string> Choices, string? Selected) SearchEnginesShownForReview =>
        SearchSection?.ShownForReview ?? ([], [], null);

    public Uri? AddressForReview(string typed) => AddressInput.Resolve(typed, _engines);

    private HistorySettings? HistorySection => _settingsPage?.SectionList.OfType<HistorySettings>().FirstOrDefault();

    public bool KeepHistoryForReview(bool keep) => HistorySection?.KeepForReview(keep) ?? false;

    public bool HistoryKeptForReview => _settings.KeepHistory;

    public bool ClearHistoryForReview(string selfCheckRoot)
    {
        if (!IsUnderForReview(_historyPath, selfCheckRoot) || HistorySection is not { } section) return false;
        section.ClearForReview();
        return true;
    }

    public bool HistoryClearedShownForReview => HistorySection?.ClearedShownForReview ?? false;

    private static bool IsUnderForReview(string path, string root) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private PrivacySettings? PrivacySection => _settingsPage?.SectionList.OfType<PrivacySettings>().FirstOrDefault();

    public bool TrackingProtectionForReview(bool on) => PrivacySection?.TrackingForReview(on) ?? false;

    public string? TrackingLevelForReview =>
        _byId.Values.Select(p => p.View?.CoreWebView2).FirstOrDefault(c => c is not null)?.Profile.PreferredTrackingPreventionLevel.ToString();

    public async Task<bool> DeleteCookiesForReviewAsync(string selfCheckRoot) =>
        IsUnderForReview(_historyPath, selfCheckRoot) && PrivacySection is { } section && await section.DeleteCookiesForReview();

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
