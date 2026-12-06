using Deckle.Lighting;

namespace Deckle.Lighting.Ambient;

// What a tick sends to one light once its colour is quantised.
internal enum AmbientPushDecision
{
    PushNew,

    // Send the previous pushed colour again : the change is under the
    // threshold, but the output needs a colour on every tick.
    HoldPrevious,

    // Send nothing : the change is under the threshold and the output
    // keeps its last state on its own.
    Drop,
}

// The change threshold (AmbientSettings.ChangeThreshold), on every
// transport. A change is the sum of absolute channel deltas against the
// last pushed colour, on the 0-765 scale: it is counted in byte steps,
// the unit of the setting, from the 16 bits the colours carry, so a
// threshold of 0 lets a change finer than one byte step through.
//
//   - The first push after start always goes out (no previous colour).
//   - A change to exact black always goes out, so a lamp can always turn
//     off whatever the threshold.
//   - A change at or above the threshold goes out.
//   - A smaller change is held on a continuous output (Hue Entertainment
//     streams a full frame on every tick, so the previous colour is sent
//     again) and dropped on a persistent one, which keeps its state on its
//     own. Ambient drives Hue Entertainment only today; the persistent case
//     stays for a driver that keeps state, such as a future Home Assistant
//     one.
//
// A lamp that stops following while the screen is still is this gate
// dropping unchanged pushes (the heartbeat's dropped count), not a capture
// fault.
internal static class AmbientPushGate
{
    // One byte step, in the 16-bit units of LightColor.
    private const double ByteStep = 257.0;

    /// <param name="previous">The last colour pushed to this light, or null
    /// before its first push.</param>
    public static AmbientPushDecision Decide(
        LightColor target,
        LightColor? previous,
        int threshold,
        bool requiresContinuousColorUpdates)
    {
        if (previous is not { } last)
            return AmbientPushDecision.PushNew;

        if (target == LightColor.Black && last != LightColor.Black)
            return AmbientPushDecision.PushNew;

        int delta = Math.Abs(target.R16 - last.R16)
                  + Math.Abs(target.G16 - last.G16)
                  + Math.Abs(target.B16 - last.B16);
        if (delta / ByteStep >= threshold)
            return AmbientPushDecision.PushNew;

        return requiresContinuousColorUpdates
            ? AmbientPushDecision.HoldPrevious
            : AmbientPushDecision.Drop;
    }
}
