namespace Deckle.Shell;

// Windows delivers hotkeys on the input desktop only, and the screen saver runs on its own "Screen-saver" desktop.
public static class HotkeyDesktopPolicy
{
    public const string ScreenSaverDesktop = "Screen-saver";

    public static bool Follows(string inputDesktop, bool screenSaverSecure) =>
        !screenSaverSecure
        && string.Equals(inputDesktop, ScreenSaverDesktop, StringComparison.OrdinalIgnoreCase);
}
