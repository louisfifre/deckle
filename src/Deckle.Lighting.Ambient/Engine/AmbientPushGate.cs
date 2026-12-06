using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

// What a tick sends to one light once its colour is quantised.
internal enum AmbientPushDecision
{
    PushNew,

    // Send the previous pushed colour again : the colour has not changed,
    // but the output needs a colour on every tick.
    HoldPrevious,

    // Send nothing : the colour has not changed and the output keeps its
    // last state on its own.
    Drop,
}

// Skips a push that would not change the light. Every change goes out,
// however small: the change threshold acts before the smoothing
// (AmbientColorSmoother), so the smoothed fade reaches the lamps on every
// tick at the 16 bits the colours carry.
//
//   - The first push after start always goes out (no previous colour).
//   - A colour different from the last pushed one goes out.
//   - The same colour is held on a continuous output (Hue Entertainment
//     streams a full frame on every tick, so the previous colour is sent
//     again) and dropped on a persistent one, which keeps its state on its
//     own. Ambient drives Hue Entertainment only today; the persistent case
//     stays for a driver that keeps state, such as a future Home Assistant
//     one.
internal static class AmbientPushGate
{
    /// <param name="previous">The last colour pushed to this light, or null
    /// before its first push.</param>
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
