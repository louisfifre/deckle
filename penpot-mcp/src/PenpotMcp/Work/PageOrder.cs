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

    /// <summary>
    /// Moves the page before the page now at slot and returns the mov-page index, which is that slot:
    /// Penpot (changes.cljc :mov-page, data.cljc insert-at-index) reads the index in the list as it
    /// stands, before the page is taken out of it.
    /// </summary>
    public int Move(Guid id, int slot)
    {
        var from = IndexOf(id);
        var page = _pages[from];
        _pages.RemoveAt(from);
        _pages.Insert(from < slot ? slot - 1 : slot, page);
        return slot;
    }
}
