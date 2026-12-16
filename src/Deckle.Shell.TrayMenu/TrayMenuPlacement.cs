namespace Deckle.Shell.TrayMenu;

internal enum TrayMenuSide
{
    Above,
    Below,
    LeftOf,
    RightOf,
}

internal static class TrayMenuPlacement
{
    internal static TrayMenuSide Choose(
        (int Left, int Top, int Right, int Bottom) anchor,
        (int Left, int Top, int Right, int Bottom) workArea)
    {
        int centerX = (anchor.Left + anchor.Right) / 2;
        int centerY = (anchor.Top + anchor.Bottom) / 2;

        if (centerY >= workArea.Bottom) return TrayMenuSide.Above;
        if (centerY < workArea.Top) return TrayMenuSide.Below;
        if (centerX >= workArea.Right) return TrayMenuSide.LeftOf;
        if (centerX < workArea.Left) return TrayMenuSide.RightOf;
        return TrayMenuSide.Above;
    }
}
