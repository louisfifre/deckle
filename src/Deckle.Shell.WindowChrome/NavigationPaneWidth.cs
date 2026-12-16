namespace Deckle.Shell.WindowChrome;

public static class NavigationPaneWidth
{
    public const double Widest = 320;

    private const double ItemMargins = 8;
    private const double ContentPresenterMargins = 4 + 8;
    private const double ContentGridRightMargin = 14;
    private const double ChevronColumn = 40 - 14;
    private const double CollapsedIconColumn = 8;
    private const double ChildIndentation = 31;

    public readonly record struct Row(int Depth, bool HasIcon, bool HasChildren, double LabelWidth);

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
