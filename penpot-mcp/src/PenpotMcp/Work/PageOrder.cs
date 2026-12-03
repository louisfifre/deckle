namespace PenpotMcp.Work;

/// <summary>Tracks the page order across a batch of page changes, so each mov-page index is computed on the order it will meet.</summary>
public sealed class PageOrder
{
    private readonly List<PenpotMcp.Penpot.PageInfo> _pages;

    public PageOrder(IEnumerable<PenpotMcp.Penpot.PageInfo> pages) => _pages = pages.ToList();

    public IReadOnlyList<PenpotMcp.Penpot.PageInfo> Pages => _pages;

    public PenpotMcp.Layout.FileLayout Layout => new(_pages.ToList());

    public int IndexOf(Guid id) => _pages.FindIndex(p => p.Id == id);

    public void Add(Guid id, string name) => _pages.Add(new PenpotMcp.Penpot.PageInfo(id, name));

    public void Rename(Guid id, string name) => _pages[IndexOf(id)] = _pages[IndexOf(id)] with { Name = name };

    /// <summary>Moves the page before the page now at slot; returns the mov-page index.</summary>
    public int Move(Guid id, int slot)
    {
        var from = IndexOf(id);
        var index = PenpotMcp.Layout.FileLayout.MoveIndex(slot, from);
        var page = _pages[from];
        _pages.RemoveAt(from);
        _pages.Insert(index, page);
        return index;
    }
}
