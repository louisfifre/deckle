namespace Deckle.Browser;

public sealed class BrowserSession
{
    private readonly List<BrowserItem> _pinned = [];
    private readonly List<BrowserItem> _tabs = [];
    private double _panelWidth = Deckle.Browser.PanelWidth.Default;

    public IReadOnlyList<BrowserItem> Pinned => _pinned;
    public IReadOnlyList<BrowserItem> Tabs => _tabs;
    public Guid? SelectedId { get; private set; }

    public double PanelWidth
    {
        get => _panelWidth;
        set => _panelWidth = Deckle.Browser.PanelWidth.Clamp(value);
    }

    public event EventHandler? Changed;

    public BrowserItem? Selected => Find(SelectedId);

    public BrowserItem? Find(Guid? id) =>
        id is null ? null : _tabs.Concat(_pinned).FirstOrDefault(i => i.Id == id);

    public BrowserItem OpenTab(string url, int? at = null)
    {
        var tab = new BrowserItem(Guid.NewGuid(), url, "", false);
        if (at is { } i) _tabs.Insert(Math.Clamp(i, 0, _tabs.Count), tab);
        else _tabs.Add(tab);
        SelectedId = tab.Id;
        RaiseChanged();
        return tab;
    }

    internal void Restore(BrowserItem item) => (item.IsPinned ? _pinned : _tabs).Add(item);

    internal void RestoreSelection(Guid? id) => SelectedId = id;

    public void Close(Guid id)
    {
        int index = _tabs.FindIndex(t => t.Id == id);
        if (index < 0) return;
        _tabs.RemoveAt(index);
        if (SelectedId == id)
        {
            SelectedId = index < _tabs.Count ? _tabs[index].Id
                : index > 0 ? _tabs[index - 1].Id
                : null;
        }
        RaiseChanged();
    }

    public void Move(Guid id, int index)
    {
        int from = _tabs.FindIndex(t => t.Id == id);
        if (from < 0) return;
        BrowserItem tab = _tabs[from];
        _tabs.RemoveAt(from);
        _tabs.Insert(Math.Clamp(index, 0, _tabs.Count), tab);
        RaiseChanged();
    }

    public void Pin(Guid tabId)
    {
        BrowserItem? tab = _tabs.FirstOrDefault(t => t.Id == tabId);
        if (tab is null) return;
        _tabs.Remove(tab);
        tab.IsPinned = true;
        tab.PinnedAddress = tab.Url;
        _pinned.Add(tab);
        RaiseChanged();
    }

    public void Deselect(Guid pinnedId)
    {
        if (SelectedId != pinnedId || _pinned.All(p => p.Id != pinnedId)) return;
        SelectedId = _tabs.Count > 0 ? _tabs[0].Id : null;
        RaiseChanged();
    }

    public void Unpin(Guid id)
    {
        BrowserItem? site = _pinned.FirstOrDefault(t => t.Id == id);
        if (site is null) return;
        _pinned.Remove(site);
        site.IsPinned = false;
        site.PinnedAddress = "";
        _tabs.Insert(0, site);
        RaiseChanged();
    }

    public void Select(Guid id)
    {
        if (Find(id) is null || SelectedId == id) return;
        SelectedId = id;
        RaiseChanged();
    }

    public void Touch() => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
