using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

public abstract record SettingArgs;

public sealed record MagnitudeArgs(
    double Minimum,
    double Maximum,
    string? Unit = null,
    bool Slider = true,
    bool Integer = false,
    Action<double>? Preview = null,
    double? Auto = null) : SettingArgs;

public sealed record TextArgs(
    string? Placeholder = null,
    bool Multiline = false,
    int? MaxLength = null) : SettingArgs;

public sealed record EditorArgs(Func<FrameworkElement> Build) : SettingArgs;

public sealed record HotkeyArgs(bool AllowUnbound) : SettingArgs;

public enum FolderPickerMode
{
    Configure,
    Editable,
    OpenOnly,
}

public sealed record PathArgs(
    FolderPickerMode Mode = FolderPickerMode.Configure,
    Func<string>? DefaultPath = null,
    bool ShowValue = false) : SettingArgs;

public sealed record ChoiceOption(object? Value, string LabelKey);

public sealed record ChoiceArgs(
    IReadOnlyList<ChoiceOption> Options,
    bool Radio = false) : SettingArgs;

public sealed record GroupArgs(IReadOnlyList<SettingDescriptor> Children) : SettingArgs;

public sealed record SectionArgs(
    IReadOnlyList<SettingDescriptor> Children,
    Func<string?>? Value = null) : SettingArgs;

public sealed record ModeArgs(
    IReadOnlyList<ChoiceOption> Options,
    IReadOnlyList<SettingDescriptor> Children) : SettingArgs;

public sealed record CurveAnchor(
    string LabelKey,
    Func<double> Get,
    Action<double> Set,
    double Minimum,
    double Maximum,
    bool Integer = false,
    Func<double>? Default = null,
    CurveAnchorRole Role = CurveAnchorRole.None);

public enum CurveAnchorRole { None, OriginX, OriginY, EndX, EndY }

public sealed record PauseStripArgs(
    string LabelKey,
    CurveAnchor MinimumSpeech,
    CurveAnchor Margin,
    Func<double> CutAfter);

public sealed record CurveArgs(
    Func<CurveFrame>? Frame = null,
    Func<CurvePoints, string?>? Describe = null,
    Func<double?>? Floor = null,
    bool AllowOutside = false,
    IReadOnlyList<CurveAnchor>? Anchors = null,
    PauseStripArgs? Pause = null) : SettingArgs;
