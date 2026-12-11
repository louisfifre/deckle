namespace Deckle.Shell.TaskbarCover;

public static class UnderlayMotion
{
    public const long FadeMs = 333;

    public static byte FadeAlpha(byte from, byte to, long elapsedMs)
    {
        double p = Math.Clamp(elapsedMs / (double)FadeMs, 0, 1);
        return (byte)Math.Round(from + (to - from) * FastOutSlowIn(p));
    }

    public static uint FadeColor(uint from, uint to, long elapsedMs)
    {
        uint color = 0;
        for (int shift = 0; shift <= 16; shift += 8)
            color |= (uint)FadeAlpha((byte)(from >> shift), (byte)(to >> shift), elapsedMs) << shift;
        return color;
    }

    public static bool FadeDone(long elapsedMs) => elapsedMs >= FadeMs;

    public static double FastOutSlowIn(double p)
    {
        double s = Math.Cbrt(Math.Clamp(p, 0, 1));
        return s * s * (3 - 2 * s);
    }
}

public readonly record struct UnderlayLook(byte Alpha, uint Color, byte Tint);

public sealed class UnderlayFade
{
    private UnderlayLook _from;
    private long _start = -1;

    public UnderlayLook Shown { get; private set; }
    public UnderlayLook Target { get; private set; }
    public bool Moving => _start >= 0;

    public void MoveTo(UnderlayLook target, bool animate, long now)
    {
        if (target == Target && (Moving || Shown == target)) return;
        if (Shown.Alpha == 0) Shown = Shown with { Color = target.Color, Tint = target.Tint };
        Target = target;
        if (!animate || Shown == target)
        {
            Shown = target;
            _start = -1;
            return;
        }
        _from = Shown;
        _start = now;
    }

    public void Tick(long now)
    {
        if (!Moving) return;
        long elapsed = now - _start;
        Shown = new UnderlayLook(
            UnderlayMotion.FadeAlpha(_from.Alpha, Target.Alpha, elapsed),
            UnderlayMotion.FadeColor(_from.Color, Target.Color, elapsed),
            UnderlayMotion.FadeAlpha(_from.Tint, Target.Tint, elapsed));
        if (UnderlayMotion.FadeDone(elapsed)) _start = -1;
    }
}
