using System;
using System.Globalization;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Catalog;

public sealed partial class SettingsComposer
{
    private void Write(SettingDescriptor s, object? value)
    {
        object? before = s.GetValue();
        s.SetValue(value);
        LogChange(s, before, s.GetValue());
    }

    private void LogChange(SettingDescriptor s, object? before, object? after)
    {
        if (DefaultEquals(before, after)) return;
        DeckleSettingsUxSource.Log.SettingWritten(
            _module ?? "",
            s.LabelKey,
            SettingValueText.Format(s, before),
            SettingValueText.Format(s, after));
    }
}

public static class SettingValueText
{
    public const string Withheld = "(changed)";

    public static string Format(SettingDescriptor s, object? value) => s.Kind switch
    {
        SettingKind.Toggle or SettingKind.Group => value is bool b ? (b ? "on" : "off") : Withheld,
        SettingKind.Magnitude => value is double d ? d.ToString("R", CultureInfo.InvariantCulture) : Withheld,
        SettingKind.Choice => FormatChoice(((ChoiceArgs)s.Args!).Options, value),
        SettingKind.Mode => FormatChoice(((ModeArgs)s.Args!).Options, value),
        SettingKind.Hotkey => value is HotkeyChord c ? $"{c.Modifiers}+0x{c.ScanCode:X}" : "unbound",
        _ => Withheld,
    };

    private static string FormatChoice(System.Collections.Generic.IReadOnlyList<ChoiceOption> options, object? value)
    {
        if (value is Enum e) return e.ToString();
        foreach (ChoiceOption option in options)
            if (Equals(option.Value, value)) return option.LabelKey;
        return Withheld;
    }
}