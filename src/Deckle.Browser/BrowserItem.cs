namespace Deckle.Browser;

public sealed class BrowserItem(Guid id, string url, string title, bool isPinned)
{
    public Guid Id { get; } = id;
    public string Url { get; set; } = url;
    public string Title { get; set; } = title;
    public bool IsPinned { get; internal set; } = isPinned;

    public string PinnedAddress { get; internal set; } = isPinned ? url : "";
}
