namespace Deckle.Shell.WindowChrome;

// ─── Navigation pane width ────────────────────────────────────────────────────
//
// One width rule for the open navigation of every Deckle window (Louis,
// 2026-11-29): it is as wide as its longest label needs, in the language the
// window shows, not the control's 320 px default. A pane wider than its words
// is dead space the page could use. No floor beyond the compact width: the
// pane holds only items, the search box lives in the title bar. 320 px, the
// control's own default, stays the ceiling, for the labels a person names (a
// folder, a project, a mailbox): a longer one trims rather than eats the page.
//
// The arithmetic lives here, apart from the control, so it can be tested
// without a window; NavigationPane.FitToLabels walks a NavigationView and
// measures its labels.
//
// The chrome around a label comes from the left-pane NavigationViewItem
// presenter template (WinUI generic.xaml, Windows App SDK 1.6): the item's
// 4 px margin each side (NavigationViewItemButtonMargin) around an icon
// column of CompactPaneLength minus those 8 px (SmallerIconWidth), so the
// two together are CompactPaneLength; the content presenter's 4 + 8 px
// (NavigationViewItemContentPresenterMargin); and the content grid's 14 px
// right margin. A node adds its 40 px chevron column, pulled 14 px back into
// that right margin (NavigationViewItemExpandChevronMargin). An item without
// an icon has its icon column shrink to 8 px (the IconCollapsed state). Each
// level of nesting indents an item 31 px, a constant of the control's code
// rather than a theme resource.
public static class NavigationPaneWidth
{
    public const double Widest = 320;

    private const double ItemMargins = 8;
    private const double ContentPresenterMargins = 4 + 8;
    private const double ContentGridRightMargin = 14;
    private const double ChevronColumn = 40 - 14;
    private const double CollapsedIconColumn = 8;
    private const double ChildIndentation = 31;

    /// <summary>One item of the pane. <paramref name="LabelWidth"/> is what
    /// its content needs on one line: the text, plus what the window sets
    /// beside it.</summary>
    public readonly record struct Row(int Depth, bool HasIcon, bool HasChildren, double LabelWidth);

    /// <summary>The open pane's width: its widest row, between the compact
    /// width and <see cref="Widest"/>, in whole pixels.</summary>
    public static double Of(IEnumerable<Row> rows, double compactPaneLength)
    {
        double widest = compactPaneLength;
        foreach (Row row in rows) widest = Math.Max(widest, WidthOf(row, compactPaneLength));
        return Math.Ceiling(Math.Min(widest, Widest));
    }

    private static double WidthOf(Row row, double compactPaneLength) =>
        ItemMargins
        + row.Depth * ChildIndentation
        + (row.HasIcon ? compactPaneLength - ItemMargins : CollapsedIconColumn)
        + ContentPresenterMargins + ContentGridRightMargin
        + row.LabelWidth
        + (row.HasChildren ? ChevronColumn : 0);
}
