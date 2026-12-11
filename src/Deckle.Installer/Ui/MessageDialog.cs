using System.Runtime.InteropServices;

namespace Deckle.Installer;

internal static partial class MessageDialog
{
    public static void Error(nint owner, string text) =>
        MessageBoxW(owner, text, "Deckle Setup", MB_OK | MB_ICONERROR);

    public static bool Confirm(nint owner, string text, string title) =>
        MessageBoxW(owner, text, title, MB_YESNO | MB_ICONQUESTION) == IDYES;

    public static bool ConfirmDestructive(nint owner, string text, string title) =>
        MessageBoxW(owner, text, title, MB_YESNO | MB_ICONWARNING | MB_DEFBUTTON2) == IDYES;

    private const uint MB_OK = 0x0;
    private const uint MB_YESNO = 0x4;
    private const uint MB_ICONERROR = 0x10;
    private const uint MB_ICONQUESTION = 0x20;
    private const uint MB_ICONWARNING = 0x30;
    private const uint MB_DEFBUTTON2 = 0x100;
    private const int IDYES = 6;

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);
}
