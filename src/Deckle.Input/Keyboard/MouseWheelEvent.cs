namespace Deckle.Input;

// Wheel delta is +-120 per notch on classic wheels; high-resolution wheels send finer or batched multiples.
public readonly record struct MouseWheelEvent(
    WheelAxis Axis,
    short Delta,
    double TimestampMs,
    IntPtr Device,
    WheelEventSource Source,
    bool IsInjected = false,
    WheelInputState InputState = WheelInputState.None);

[Flags]
public enum WheelInputState
{
    None = 0,
    Shift = 1 << 0,
    Control = 1 << 1,
    Alt = 1 << 2,
    LeftButton = 1 << 3,
    RightButton = 1 << 4,
    MiddleButton = 1 << 5,
    XButton1 = 1 << 6,
    XButton2 = 1 << 7,
}

public enum WheelAxis
{
    Vertical,
    Horizontal,
}

public enum WheelEventSource
{
    RawInput,
    MessageHook,
}

internal static class MouseWheelTimestamp
{
    public static double ToSharedClock(
        uint eventTime,
        uint currentTick,
        double currentSharedMs)
    {
        uint ageMs = unchecked(currentTick - eventTime);
        return ageMs <= int.MaxValue
            ? currentSharedMs - ageMs
            : currentSharedMs;
    }
}
