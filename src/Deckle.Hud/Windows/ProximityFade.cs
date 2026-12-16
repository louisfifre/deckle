using System;

namespace Deckle.Hud;

internal static class ProximityFade
{
    public static double DistanceToRectPx(int cursorX, int cursorY, int left, int top, int right, int bottom)
    {
        int dx = cursorX < left ? left - cursorX : cursorX > right ? cursorX - right : 0;
        int dy = cursorY < top ? top - cursorY : cursorY > bottom ? cursorY - bottom : 0;
        return Math.Sqrt((double)dx * dx + (double)dy * dy);
    }

    public static byte Alpha(double distancePx, double dpiScale, double nearDip, double farDip, byte nearAlpha, byte farAlpha)
    {
        double nearPx = nearDip * dpiScale;
        double farPx = farDip * dpiScale;
        double t = Math.Clamp((distancePx - nearPx) / (farPx - nearPx), 0.0, 1.0);
        double eased = t * t * (3.0 - 2.0 * t);
        return (byte)Math.Round(nearAlpha + eased * (farAlpha - nearAlpha));
    }
}
