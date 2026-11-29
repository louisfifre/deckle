using System.Diagnostics;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: what the timed walk presses and reads ───────────────────
//
// As BrowserWindow.Gestures: a control is pressed through its own automation
// peer, and what the walk reads is read, never set. What the timed walk adds
// (TimedWalk): a tab's line pressed, the lines and the list read as drawn, and
// a hook that stamps the engine's NavigationStarting on the walk's own clock.
public sealed partial class BrowserWindow
{
    /// <summary>A tab's own line in the panel's list, pressed through its automation peer (its
    /// selection pattern, from the list's own peer: what a click on the line ends in). False when the line has no peer.</summary>
    public bool ClickTabLineForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && InvokePeer(PeerOf(TabList)?.GetChildren()?.OfType<ItemAutomationPeer>().FirstOrDefault(p => ReferenceEquals(p.Item, panel)));

    /// <summary>Whether the tab's line is in the panel's list and laid out.</summary>
    public bool TabLineDrawnForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is ListViewItem { ActualWidth: > 0, ActualHeight: > 0 };

    /// <summary>Whether the address field's list of suggestions is open.</summary>
    public bool SuggestionListOpenForReview => AddressBox.IsSuggestionListOpen;

    /// <summary>Hands the walk each NavigationStarting of the shown page's web view, with
    /// Stopwatch.GetTimestamp() read as the handler runs (the walk's clock for the end of
    /// D1.5; the handler is added after the window's own, which has run just before it).
    /// Null when the shown page has no web view yet. Dispose to stop.</summary>
    public IDisposable? WatchNavigationStartingForReview(Action<string, long> seen)
    {
        if (ShownCore is not { } core) return null;
        void OnStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args) =>
            seen(args.Uri, Stopwatch.GetTimestamp());
        core.NavigationStarting += OnStarting;
        return new Watch(() => core.NavigationStarting -= OnStarting);
    }

    private sealed class Watch(Action stop) : IDisposable
    {
        private Action? _stop = stop;

        public void Dispose()
        {
            _stop?.Invoke();
            _stop = null;
        }
    }
}
