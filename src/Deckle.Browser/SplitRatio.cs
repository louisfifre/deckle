namespace Deckle.Browser;

public static class SplitRatio
{
    public const double Min = 0.25;
    public const double Max = 0.75;
    public const double Default = 0.5;
    public const double Step = 0.05;

    public static double Clamp(double ratio) =>
        double.IsNaN(ratio) ? Default : Math.Clamp(ratio, Min, Max);

    public static double FromDrag(double dividerCentre, double width) =>
        width > 0 ? Clamp(dividerCentre / width) : Default;

    public static double Nudge(double ratio, int direction) =>
        Clamp(Math.Round(Clamp(ratio) + Math.Sign(direction) * Step, 4));
}
