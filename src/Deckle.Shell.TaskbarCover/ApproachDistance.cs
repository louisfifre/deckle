using Deckle.Core;

namespace Deckle.Shell.TaskbarCover;

public static class ApproachDistance
{
    public const int MinimumDip = 10;
    public const int MaximumDip = 3840;

    public const int FallbackSliderMaximumDip = 960;

    public static int SliderMaximum(int halfScreenDip)
        => Math.Clamp(halfScreenDip, MinimumDip * 2, MaximumDip);

    public const string UnitLabel = "DIP";

    public const int DefaultDip = Spacing.Large;

    public static int Clamp(int dip) => Math.Clamp(dip, MinimumDip, MaximumDip);
}
