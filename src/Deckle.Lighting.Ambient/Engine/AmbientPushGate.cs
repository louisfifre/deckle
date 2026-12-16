using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

internal enum AmbientPushDecision
{
    PushNew,

    HoldPrevious,

    Drop,
}

// Hue Entertainment streams a full frame every tick, so an unchanged colour must be sent again, not dropped.
internal static class AmbientPushGate
{
    public static AmbientPushDecision Decide(
        LightColor target,
        LightColor? previous,
        bool requiresContinuousColorUpdates)
    {
        if (previous is not { } last || target != last)
            return AmbientPushDecision.PushNew;

        return requiresContinuousColorUpdates
            ? AmbientPushDecision.HoldPrevious
            : AmbientPushDecision.Drop;
    }
}
