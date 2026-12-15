namespace Deckle.Shell.TrayMenu;

// Decides the position and size a shown anchor takes when Windows proposes another one: the pinned rect wins wherever the message moves or sizes.
internal static class TrayAnchorPin
{
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;

    internal static (int X, int Y, int Cx, int Cy, bool Changed) Hold(
        (int X, int Y, int Cx, int Cy, uint Flags) proposed,
        (int Left, int Top, int Right, int Bottom) pinned)
    {
        bool moves = (proposed.Flags & SWP_NOMOVE) == 0;
        bool sizes = (proposed.Flags & SWP_NOSIZE) == 0;
        int x = moves ? pinned.Left : proposed.X;
        int y = moves ? pinned.Top : proposed.Y;
        int cx = sizes ? pinned.Right - pinned.Left : proposed.Cx;
        int cy = sizes ? pinned.Bottom - pinned.Top : proposed.Cy;
        bool changed = x != proposed.X || y != proposed.Y || cx != proposed.Cx || cy != proposed.Cy;
        return (x, y, cx, cy, changed);
    }
}
