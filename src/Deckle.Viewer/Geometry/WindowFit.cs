namespace Deckle.Viewer.Geometry;

// The size of the viewer's window, in physical pixels. The window holds the
// picture and nothing else, so its size is the picture's shape: as large as
// the work area allows less a margin on every side, never larger than the
// picture itself, so that a small picture is not shown blurred.
public static class WindowFit
{
    // The free band kept between the window and each edge of the work area,
    // in device-independent pixels.
    public const double MarginDip = 24;

    public static (int Width, int Height) Fit(int pictureWidth, int pictureHeight, int areaWidth, int areaHeight, double scale)
    {
        if (pictureWidth <= 0 || pictureHeight <= 0) return (1, 1);
        int margin = (int)Math.Round(MarginDip * scale);
        double maxW = Math.Max(1, areaWidth - 2 * margin);
        double maxH = Math.Max(1, areaHeight - 2 * margin);
        double f = Math.Min(1.0, Math.Min(maxW / pictureWidth, maxH / pictureHeight));
        return (Math.Max(1, (int)Math.Round(pictureWidth * f)), Math.Max(1, (int)Math.Round(pictureHeight * f)));
    }

    // The bounds the door is asked for: the largest the window can show, so
    // that the first picture shown is decoded once and scaled once.
    public static (uint Width, uint Height) Bounds(int areaWidth, int areaHeight, double scale)
    {
        int margin = (int)Math.Round(MarginDip * scale);
        return ((uint)Math.Max(1, areaWidth - 2 * margin), (uint)Math.Max(1, areaHeight - 2 * margin));
    }

    // A window dragged by one of its edges keeps the picture's shape: the
    // side the person drags leads, and the other follows. A corner follows
    // the larger of the two moves.
    public static (int Width, int Height) KeepShape(int width, int height, double ratio, SizingEdge edge)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        bool widthLeads = edge switch
        {
            SizingEdge.Left or SizingEdge.Right => true,
            SizingEdge.Top or SizingEdge.Bottom => false,
            _ => width / ratio >= height,
        };
        return widthLeads
            ? (width, Math.Max(1, (int)Math.Round(width / ratio)))
            : (Math.Max(1, (int)Math.Round(height * ratio)), height);
    }
}

public enum SizingEdge { Left, Right, Top, Bottom, Corner }
