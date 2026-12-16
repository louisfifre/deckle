using System;
using System.Runtime.InteropServices;

namespace Deckle.Catalog;

// GetKeyNameTextW reads the scancode from lParam bits 16-23 and the extended flag from bit 24; the name follows the layout.
internal static class HotkeyKeyNames
{
    private const uint ExtendedPrefix = 0xE000;

    public static string Get(uint scanCode)
    {
        int lParam = (int)((scanCode & 0xFF) << 16);
        if ((scanCode & 0xFF00) == ExtendedPrefix) lParam |= 1 << 24;

        var buffer = new char[64];
        int length = GetKeyNameTextW(lParam, buffer, buffer.Length);

        return length > 0 ? new string(buffer, 0, length) : $"Key 0x{scanCode:X2}";
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetKeyNameTextW(int lParam, [Out] char[] lpString, int cchSize);
}
