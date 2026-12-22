namespace Deckle.Catalog;

public readonly record struct TimelineBlock(double From, double To);

public readonly record struct TimelineLabel(double At, string Text);

public static class TimelineGeometry
{
    public static IReadOnlyList<TimelineBlock> Gaps(double length, IReadOnlyList<TimelineBlock> blocks)
    {
        var gaps = new List<TimelineBlock>();
        double end = 0;
        foreach (TimelineBlock block in blocks)
        {
            if (block.From > end) gaps.Add(new TimelineBlock(end, block.From));
            end = Math.Max(end, block.To);
        }
        if (length > end) gaps.Add(new TimelineBlock(end, length));
        return gaps;
    }

    public static double?[] PlaceLabels(
        IReadOnlyList<double> centres, IReadOnlyList<double> widths, double available, double spacing)
    {
        var lefts = new double?[centres.Count];
        double free = 0;
        for (int i = 0; i < centres.Count; i++)
        {
            double left = Math.Clamp(centres[i] - widths[i] / 2, 0, Math.Max(0, available - widths[i]));
            if (left < free) continue;
            lefts[i] = left;
            free = left + widths[i] + spacing;
        }
        return lefts;
    }
}
