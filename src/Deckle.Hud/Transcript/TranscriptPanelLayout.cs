using System;
using Windows.Graphics;

namespace Deckle.Hud;

internal static class TranscriptPanelLayout
{
    public static int MaxVisibleLines(int workAreaHeightDip, int edgeMarginDip, int verticalPaddingDip, double lineHeightDip)
    {
        double available = workAreaHeightDip - 2 * edgeMarginDip - verticalPaddingDip;
        return Math.Max(1, (int)Math.Floor(available / lineHeightDip));
    }

    public static int VisibleLines(int contentLines, int maxLines) =>
        Math.Max(1, Math.Min(contentLines, maxLines));

    public static string TrimToBudget(string text, int maxCharacters)
    {
        if (text.Length <= maxCharacters) return text;

        int cut = text.Length - maxCharacters;
        int paragraph = text.IndexOf("\n\n", cut, StringComparison.Ordinal);
        if (paragraph >= 0 && text.Length - paragraph >= maxCharacters / 2)
            return text[(paragraph + 2)..];

        int space = text.IndexOf(' ', cut);
        return space >= 0 && text.Length - space >= maxCharacters / 2
            ? text[(space + 1)..]
            : text[cut..];
    }

    public static RectInt32 ComputeRectPx(
        RectInt32 workAreaPx, double dpiScale, bool rightSide,
        int widthDip, int edgeMarginDip, int verticalPaddingDip, double lineHeightDip, int visibleLines)
    {
        int height = (int)Math.Round((verticalPaddingDip + visibleLines * lineHeightDip) * dpiScale);
        int width = (int)Math.Round(widthDip * dpiScale);
        int margin = (int)Math.Round(edgeMarginDip * dpiScale);

        int x = rightSide
            ? workAreaPx.X + workAreaPx.Width - margin - width
            : workAreaPx.X + margin;
        int y = workAreaPx.Y + workAreaPx.Height - margin - height;

        return new RectInt32(x, y, width, height);
    }
}
