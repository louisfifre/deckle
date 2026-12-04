using Deckle.Browser;

namespace Deckle.Browser.Views;

// What the Settings sections reach of the window: its state and the few actions
// that need the window itself. A private window's context writes nothing to
// disk: the window gives it saving actions that do nothing.
internal sealed class BrowserSettingsContext(bool isPrivate, SearchEngines engines, Action saveEngines, BrowserSettings settings, Action saveSettings, History history, Action saveHistory, Func<Task<bool>> deleteCookies, SitePermissions permissions, Action<StoredPermission> removePermission)
{
    /// <summary>The window is a private one: it keeps its settings in memory.</summary>
    public bool IsPrivate { get; } = isPrivate;

    /// <summary>The search engines the address field uses.</summary>
    public SearchEngines Engines { get; } = engines;

    /// <summary>Writes the search engines, at the end of the gesture that changed them.</summary>
    public Action SaveEngines { get; } = saveEngines;

    /// <summary>The browser's own settings (history kept, tracking protection).</summary>
    public BrowserSettings Settings { get; } = settings;

    /// <summary>Writes the settings, at the end of the gesture that changed them.</summary>
    public Action SaveSettings { get; } = saveSettings;

    /// <summary>The pages visited.</summary>
    public History History { get; } = history;

    /// <summary>Writes the history now, not at the next timer.</summary>
    public Action SaveHistory { get; } = saveHistory;

    /// <summary>Deletes the cookies of the window's profile; false when it could not.</summary>
    public Func<Task<bool>> DeleteCookies { get; } = deleteCookies;

    public SitePermissions Permissions { get; } = permissions;

    public Action<StoredPermission> RemovePermission { get; } = removePermission;
}
