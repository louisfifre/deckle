namespace Deckle.Browser;

// One page the panel lists, pinned or open as a tab. It keeps its Id when it
// is pinned or unpinned, so the view that shows it keeps its web view.
public sealed class BrowserItem(Guid id, string url, string title, bool isPinned)
{
    public Guid Id { get; } = id;
    public string Url { get; set; } = url;
    public string Title { get; set; } = title;
    public bool IsPinned { get; internal set; } = isPinned;

    // The address the site was pinned at, where Ctrl+W takes it back to and where
    // it loads again once closed. Empty on a tab. (Url follows the page.)
    public string PinnedAddress { get; internal set; } = isPinned ? url : "";
}
