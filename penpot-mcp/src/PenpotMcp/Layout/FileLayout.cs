using PenpotMcp.Penpot;

namespace PenpotMcp.Layout;

public enum Section { Cover, References, WorkInProgress, Archives }

/// <summary>
/// Sections of an application file, read from the ordered pages. The cover page is the first
/// page and belongs to Cover; References, WorkInProgress and Archives titles open their sections.
/// A separator belongs to the section above it (last title above it).
/// Index* members are slots in the current list (positions to insert before); turn them into a
/// mov-page index with MoveIndex.
/// </summary>
public sealed class FileLayout
{
    private static readonly string[] Titles =
        [PageNames.Cover, PageNames.References, PageNames.WorkInProgress, PageNames.Archives];

    private readonly IReadOnlyList<PageInfo> _pages;

    public FileLayout(IReadOnlyList<PageInfo> pages) => _pages = pages;

    private static bool IsSectionTitle(string name) =>
        name == PageNames.References || name == PageNames.WorkInProgress || name == PageNames.Archives;

    private static Section TitleSection(string name) => name switch
    {
        PageNames.References => Section.References,
        PageNames.WorkInProgress => Section.WorkInProgress,
        PageNames.Archives => Section.Archives,
        _ => Section.Cover,
    };

    private int IndexOfTitle(string name)
    {
        for (var i = 0; i < _pages.Count; i++) if (_pages[i].Name == name) return i;
        return -1;
    }

    public Section SectionOf(Guid pageId)
    {
        var section = Section.Cover;
        foreach (var page in _pages)
        {
            if (IsSectionTitle(page.Name)) section = TitleSection(page.Name);
            if (page.Id == pageId) return section;
        }
        throw new KeyNotFoundException($"The page {pageId} is not in this file.");
    }

    public IReadOnlyList<PageInfo> PagesIn(Section section)
    {
        var result = new List<PageInfo>();
        var current = Section.Cover;
        foreach (var page in _pages)
        {
            if (IsSectionTitle(page.Name)) { current = TitleSection(page.Name); continue; }
            if (page.Name == PageNames.Separator) continue;
            if (current == section) result.Add(page);
        }
        return result;
    }

    public IReadOnlyList<string> MissingTitles =>
        Titles.Where(t => IndexOfTitle(t) < 0).ToList();

    public bool IsWellFormed
    {
        get
        {
            var last = -1;
            foreach (var title in Titles)
            {
                var at = IndexOfTitle(title);
                if (at <= last) return false;
                last = at;
            }
            return true;
        }
    }

    /// <summary>Slot after the last page of the section opened by the title, before the next separator or title.</summary>
    private int EndOf(string title)
    {
        var at = IndexOfTitle(title);
        if (at < 0) throw new InvalidOperationException($"The page '{title}' is missing: this file does not follow the layout.");
        var i = at + 1;
        while (i < _pages.Count && _pages[i].Name != PageNames.Separator && !IsSectionTitle(_pages[i].Name)) i++;
        return i;
    }

    public int IndexForNewExploration => EndOf(PageNames.WorkInProgress);

    public int IndexEndOfReferences => EndOf(PageNames.References);

    public int IndexTopOfArchives
    {
        get
        {
            var at = IndexOfTitle(PageNames.Archives);
            if (at < 0) throw new InvalidOperationException($"The page '{PageNames.Archives}' is missing: this file does not follow the layout.");
            return at + 1;
        }
    }

    /// <summary>
    /// The mov-page index for a page moved from currentIndex to a slot of the current list:
    /// the position in the list after the moved page is removed. A page just added at the end
    /// and not yet in the list passes currentIndex = null.
    /// </summary>
    public static int MoveIndex(int slot, int? currentIndex)
    {
        // mov-page index semantics not measured
        return currentIndex is int from && from < slot ? slot - 1 : slot;
    }
}
