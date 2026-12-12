namespace Deckle.Browser;

// The width of the open panel, in device-independent pixels: the person drags
// the panel's right edge, and the width stays within these bounds (a panel
// narrower than Min cuts the address field and the pinned tiles, one wider than
// Max leaves the page too little). The rail's width is the control's own and
// is not part of this rule.
public static class PanelWidth
{
    public const double Min = 240;
    public const double Max = 480;
    public const double Default = 300;

    /// <summary>The width brought within the bounds; a value that is no number
    /// (NaN) is the default.</summary>
    public static double Clamp(double width) =>
        double.IsNaN(width) ? Default : Math.Clamp(width, Min, Max);
}
