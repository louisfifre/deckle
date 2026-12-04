namespace Deckle.Browser.Views;

// What the Settings sections reach of the window: its state and the few actions
// that need the window itself. A private window's context writes nothing to
// disk (the window gives it no saving action).
internal sealed class BrowserSettingsContext(bool isPrivate)
{
    /// <summary>The window is a private one: it keeps its settings in memory.</summary>
    public bool IsPrivate { get; } = isPrivate;
}
