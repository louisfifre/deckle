namespace Deckle.Browser;

public static class PanelWidth
{
    public const double Min = 240;
    public const double Max = 480;
    public const double Default = 300;

    public static double Clamp(double width) =>
        double.IsNaN(width) ? Default : Math.Clamp(width, Min, Max);
}
