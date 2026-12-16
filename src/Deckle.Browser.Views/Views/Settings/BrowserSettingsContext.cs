using Deckle.Browser;

namespace Deckle.Browser.Views;

internal sealed class BrowserSettingsContext(bool isPrivate, SearchEngines engines, Action saveEngines, BrowserSettings settings, Action saveSettings, History history, Action saveHistory, Func<Task<bool>> deleteCookies, SitePermissions permissions, Action<StoredPermission> removePermission)
{
    public bool IsPrivate { get; } = isPrivate;

    public SearchEngines Engines { get; } = engines;

    public Action SaveEngines { get; } = saveEngines;

    public BrowserSettings Settings { get; } = settings;

    public Action SaveSettings { get; } = saveSettings;

    public History History { get; } = history;

    public Action SaveHistory { get; } = saveHistory;

    public Func<Task<bool>> DeleteCookies { get; } = deleteCookies;

    public SitePermissions Permissions { get; } = permissions;

    public Action<StoredPermission> RemovePermission { get; } = removePermission;
}
