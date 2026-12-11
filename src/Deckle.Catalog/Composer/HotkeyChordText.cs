using System;
using System.Collections.Generic;
using Deckle.Core;

namespace Deckle.Catalog;

public static class HotkeyChordText
{
    public static string? Format(HotkeyChord? chord)
        => Format(chord, HotkeyKeyNames.Get);

    public static string? Format(HotkeyChord? chord, Func<uint, string> keyName)
    {
        if (chord is not { } c) return null;

        var parts = new List<string>(5);
        if (c.Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (c.Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (c.Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (c.Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        if (c.ScanCode != 0) parts.Add(keyName(c.ScanCode));

        return string.Join(" + ", parts);
    }
}
