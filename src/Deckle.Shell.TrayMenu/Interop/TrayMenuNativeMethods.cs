namespace Deckle.Shell.TrayMenu;

internal static class TrayMenuNativeMethods
{
    public const uint WS_POPUP       = 0x80000000;
    public const uint WS_BORDER      = 0x00800000;
    public const uint WS_SYSMENU     = 0x00080000;
    public const uint WS_POPUPWINDOW = WS_POPUP | WS_BORDER | WS_SYSMENU;

    public const int SW_SHOWNORMAL = 1;
}
