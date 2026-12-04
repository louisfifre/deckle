using Deckle.Browser;

namespace Deckle.Browser.Views;

// What the Settings sections reach of the window: its state and the few actions
// that need the window itself. A private window's context writes nothing to
// disk: the window gives it saving actions that do nothing.
internal sealed class BrowserSettingsContext(bool isPrivate, SearchEngines engines, Action saveEngines)
{
    /// <summary>The window is a private one: it keeps its settings in memory.</summary>
    public bool IsPrivate { get; } = isPrivate;

    /// <summary>The search engines the address field uses.</summary>
    public SearchEngines Engines { get; } = engines;

    /// <summary>Writes the search engines, at the end of the gesture that changed them.</summary>
    public Action SaveEngines { get; } = saveEngines;
}
