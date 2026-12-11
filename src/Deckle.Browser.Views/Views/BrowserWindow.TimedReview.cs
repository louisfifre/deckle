using System.Diagnostics;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    public bool ClickTabLineForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && InvokePeer(PeerOf(TabList)?.GetChildren()?.OfType<ItemAutomationPeer>().FirstOrDefault(p => ReferenceEquals(p.Item, panel)));

    public bool TabLineDrawnForReview(Guid id) =>
        _byId.TryGetValue(id, out PanelItem? panel)
        && TabList.ContainerFromItem(panel) is ListViewItem { ActualWidth: > 0, ActualHeight: > 0 };

    public bool SuggestionListOpenForReview => AddressBox.IsSuggestionListOpen;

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
