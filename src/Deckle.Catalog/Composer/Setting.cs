using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Deckle.Core;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

public static class Setting
{
    public static SettingDescriptor Toggle(
        string labelKey,
        Func<bool> get,
        Action<bool> set,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<bool>? defaultValue = null,
        Func<XamlRoot, Task<bool>>? confirmOnEnable = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Toggle,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            GetValue = () => get(),
            SetValue = value => set((bool)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            ConfirmOnEnable = confirmOnEnable,
            Advisory = advisory,
        };

    public static SettingDescriptor Magnitude(
        string labelKey,
        Func<double> get,
        Action<double> set,
        MagnitudeArgs args,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<double>? defaultValue = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Magnitude,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args,
            GetValue = () => get(),
            SetValue = value => set((double)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            Advisory = advisory,
        };

    public static SettingDescriptor Text(
        string labelKey,
        Func<string> get,
        Action<string> set,
        TextArgs? args = null,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<string>? defaultValue = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Text,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args ?? new TextArgs(),
            GetValue = () => get(),
            SetValue = value => set((string)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            Advisory = advisory,
        };

    public static SettingDescriptor Hotkey(
        string labelKey,
        Func<HotkeyChord?> get,
        Action<HotkeyChord?> set,
        HotkeyArgs args,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? visibleWhen = null,
        Func<HotkeyChord?>? defaultValue = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Hotkey,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args,
            GetValue = () => get(),
            SetValue = value => set((HotkeyChord?)value),
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            Advisory = advisory,
        };

    public static SettingDescriptor Path(
        string labelKey,
        Func<string> get,
        Action<string> set,
        PathArgs args,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<string>? defaultValue = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Path,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args,
            GetValue = () => get(),
            SetValue = value => set((string)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            Advisory = advisory,
        };

    public static SettingDescriptor Choice<T>(
        string labelKey,
        Func<T> get,
        Action<T> set,
        IReadOnlyList<(T Value, string LabelKey)> options,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<T>? defaultValue = null,
        Func<string?>? advisory = null)
        => Choice(labelKey, get, set, options, radio: false,
            glyph, isAdvanced, enabledWhen, visibleWhen, defaultValue, advisory);

    public static SettingDescriptor Radio<T>(
        string labelKey,
        Func<T> get,
        Action<T> set,
        IReadOnlyList<(T Value, string LabelKey)> options,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<T>? defaultValue = null,
        Func<string?>? advisory = null)
        => Choice(labelKey, get, set, options, radio: true,
            glyph, isAdvanced, enabledWhen, visibleWhen, defaultValue, advisory);

    private static SettingDescriptor Choice<T>(
        string labelKey,
        Func<T> get,
        Action<T> set,
        IReadOnlyList<(T Value, string LabelKey)> options,
        bool radio,
        string? glyph,
        bool isAdvanced,
        Func<bool>? enabledWhen,
        Func<bool>? visibleWhen,
        Func<T>? defaultValue,
        Func<string?>? advisory)
    {
        var boxed = new List<ChoiceOption>(options.Count);
        foreach ((T value, string optionKey) in options)
            boxed.Add(new ChoiceOption(value, optionKey));

        return new()
        {
            Kind = SettingKind.Choice,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = new ChoiceArgs(boxed, radio),
            GetValue = () => get(),
            SetValue = value => set((T)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            Advisory = advisory,
        };
    }

    public static SettingDescriptor Editor<T>(
        string labelKey,
        Func<T> get,
        Action<T> set,
        EditorArgs args,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<T>? defaultValue = null) => new()
        {
            Kind = SettingKind.Editor,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args,
            GetValue = () => get(),
            SetValue = value => set((T)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
        };

    public static SettingDescriptor Group(
        string labelKey,
        Func<bool> get,
        Action<bool> set,
        IReadOnlyList<SettingDescriptor> children,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<bool>? defaultValue = null,
        Func<XamlRoot, Task<bool>>? confirmOnEnable = null,
        Func<string?>? advisory = null) => new()
        {
            Kind = SettingKind.Group,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = new GroupArgs(children),
            GetValue = () => get(),
            SetValue = value => set((bool)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
            ConfirmOnEnable = confirmOnEnable,
            Advisory = advisory,
        };

    public static SettingDescriptor Section(
        string labelKey,
        IReadOnlyList<SettingDescriptor> children,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? visibleWhen = null,
        Func<string?>? value = null) => new()
        {
            Kind = SettingKind.Section,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = new SectionArgs(children, value),
            GetValue = () => null,
            SetValue = _ => { },
            VisibleWhen = visibleWhen,
        };

    public static SettingDescriptor Mode<T>(
        string labelKey,
        Func<T> get,
        Action<T> set,
        IReadOnlyList<(T Value, string LabelKey)> options,
        IReadOnlyList<SettingDescriptor> children,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<T>? defaultValue = null,
        Func<string?>? advisory = null)
    {
        var boxed = new List<ChoiceOption>(options.Count);
        foreach ((T value, string optionKey) in options)
            boxed.Add(new ChoiceOption(value, optionKey));

        return new()
        {
            Advisory = advisory,
            Kind = SettingKind.Mode,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = new ModeArgs(boxed, children),
            GetValue = () => get(),
            SetValue = value => set((T)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
        };
    }

    public static SettingDescriptor Curve(
        string labelKey,
        Func<CurvePoints> get,
        Action<CurvePoints> set,
        CurveArgs? args = null,
        string? glyph = null,
        bool isAdvanced = false,
        Func<bool>? enabledWhen = null,
        Func<bool>? visibleWhen = null,
        Func<CurvePoints>? defaultValue = null) => new()
        {
            Kind = SettingKind.Curve,
            LabelKey = labelKey,
            Glyph = glyph,
            IsAdvanced = isAdvanced,
            Args = args ?? new CurveArgs(),
            GetValue = () => get(),
            SetValue = value => set((CurvePoints)value!),
            EnabledWhen = enabledWhen,
            VisibleWhen = visibleWhen,
            Default = defaultValue is null ? null : () => defaultValue(),
        };
}
