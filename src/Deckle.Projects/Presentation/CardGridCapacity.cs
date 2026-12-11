namespace Deckle.Projects;

public sealed record CardGridPlan(int Columns, int Places, int CardsShown, int MoreCount)
{
    public bool ShowsMoreTile => MoreCount > 0;

    public string MoreText => $"+ {MoreCount} more";
}

public static class CardGridCapacity
{
    public const double MinCardWidth = 240;
    public const double Gap = 12;
    public const int Rows = 3;

    public static int Columns(double width)
    {
        if (double.IsNaN(width) || width <= 0) return 1;
        return Math.Max(1, (int)Math.Floor((width + Gap) / (MinCardWidth + Gap)));
    }

    public static CardGridPlan Plan(double width, int itemCount)
    {
        int columns = Columns(width);
        int places = Rows * columns;
        int count = Math.Max(0, itemCount);

        if (count <= places) return new CardGridPlan(columns, places, count, 0);

        int shown = places - 1;
        return new CardGridPlan(columns, places, shown, count - shown);
    }
}
