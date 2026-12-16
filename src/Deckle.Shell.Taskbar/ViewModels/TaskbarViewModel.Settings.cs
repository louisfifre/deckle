using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Shell.Taskbar;

public partial class TaskbarViewModel
{
    private const string ProblemNotAppliedKey = "TaskbarPage_ProblemNotApplied";
    private const string ProblemContestedKey = "TaskbarPage_ProblemContested";
    private const string ProblemErrorKey = "TaskbarPage_ProblemError";
    private const string ProblemNeedsDownloadKey = "TaskbarPage_ProblemNeedsDownload";
    private const string HorizontalBarKey = "TaskbarPage_HorizontalBarNoEffect";

    public bool IsSupported => TaskbarPlatformGate.Current == TaskbarSupport.Supported;

    internal string? UnsupportedMessageKey => TaskbarPlatformGate.MessageKey(TaskbarPlatformGate.Current);

    public string? UnsupportedMessage =>
        UnsupportedMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    public IReadOnlyList<SettingDescriptor> BarManifest =>
    [
        Setting.Choice<TaskbarBackground>(
            "TaskbarPage_BackgroundCard",
            () => Background,
            value => Background = value,
            [
                (TaskbarBackground.Native, "TaskbarPage_BackgroundDefault"),
                (TaskbarBackground.Transparent, "TaskbarPage_BackgroundTransparent"),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().Background,
            advisory: () => ProblemAdvisory(TaskbarPart.Background)),
        Setting.Group(
            "TaskbarPage_BarThicknessCard",
            () => CustomBarThickness,
            value => CustomBarThickness = value,
            [
                Pitch("TaskbarPage_BarThicknessValueCard",
                    () => BarThickness, value => BarThickness = value,
                    TaskbarCustomization.BarThicknessRange, () => new TaskbarSettings().BarThickness),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().CustomBarThickness,
            advisory: () => ProblemAdvisory(TaskbarPart.BarThickness)),
        Setting.Group(
            "TaskbarPage_CompactTaskButtonsCard",
            () => CompactTaskButtons,
            value => CompactTaskButtons = value,
            [
                Pitch("TaskbarPage_TaskButtonPitchCard",
                    () => TaskButtonPitch, value => TaskButtonPitch = value,
                    TaskbarCustomization.TaskButtonPitchRange, () => new TaskbarSettings().TaskButtonPitch),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().CompactTaskButtons,
            advisory: CompactTaskButtonsAdvisory),
        Setting.Toggle(
            "TaskbarPage_CompactClockCard",
            () => CompactClock,
            value => CompactClock = value,
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().CompactClock,
            advisory: () => ProblemAdvisory(TaskbarPart.CompactClock)),
        Setting.Group(
            "TaskbarPage_LargerThumbnailsCard",
            () => LargerThumbnails,
            value => LargerThumbnails = value,
            [
                Setting.Magnitude(
                    "TaskbarPage_ThumbnailMaxWidthCard",
                    () => ThumbnailMaxWidth,
                    value => ThumbnailMaxWidth = value,
                    new MagnitudeArgs(ThumbnailMinimumWidth, ThumbnailMaximumWidth, Unit: "px", Integer: true),
                    defaultValue: () => new TaskbarSettings().ThumbnailMaxWidth),
                Setting.Magnitude(
                    "TaskbarPage_ThumbnailMaxHeightCard",
                    () => ThumbnailMaxHeight,
                    value => ThumbnailMaxHeight = value,
                    new MagnitudeArgs(ThumbnailMinimumHeight, ThumbnailMaximumHeight, Unit: "px", Integer: true),
                    defaultValue: () => new TaskbarSettings().ThumbnailMaxHeight),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().LargerThumbnails,
            advisory: () => ProblemAdvisory(TaskbarPart.Thumbnails)),
    ];

    internal const double ThumbnailMinimumWidth = 200;
    internal const double ThumbnailMaximumWidth = 1280;
    internal const double ThumbnailMinimumHeight = 110;
    internal const double ThumbnailMaximumHeight = 720;

    public IReadOnlyList<SettingDescriptor> TrayManifest =>
    [
        Setting.Toggle(
            "TaskbarPage_ShowAllTrayIconsCard",
            () => ShowAllTrayIcons,
            value => ShowAllTrayIcons = value,
            defaultValue: () => new TaskbarSettings().ShowAllTrayIcons,
            advisory: TrayAdvisory),
        Setting.Group(
            "TaskbarPage_CompactTrayCard",
            () => CompactTray,
            value => CompactTray = value,
            [
                Pitch("TaskbarPage_TrayIconPitchCard",
                    () => TrayIconPitch, value => TrayIconPitch = value,
                    TaskbarCustomization.TrayPitchRange, () => new TaskbarSettings().TrayIconPitch),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().CompactTray,
            advisory: CompactTrayAdvisory),
    ];

    private static SettingDescriptor Pitch(
        string labelKey, Func<int> get, Action<int> set, PixelRange range, Func<int> defaultValue) =>
        Setting.Magnitude(
            labelKey,
            () => get(),
            value => set(range.Clamp((int)Math.Round(value))),
            new MagnitudeArgs(range.Minimum, range.Maximum, Unit: "px", Integer: true),
            defaultValue: () => defaultValue());

    public IReadOnlyList<SettingDescriptor> StartManifest =>
    [
        Setting.Toggle(
            "TaskbarPage_StartMenuFullHeightCard",
            () => StartMenuFullHeight,
            value => StartMenuFullHeight = value,
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().StartMenuFullHeight,
            advisory: () => ProblemAdvisory(TaskbarPart.StartMenuHeight)),
        Setting.Mode<StartMenuWidth>(
            "TaskbarPage_StartMenuWidthCard",
            () => StartMenuWidth,
            value => StartMenuWidth = value,
            [
                (StartMenuWidth.Native, "TaskbarPage_StartMenuWidthDefault"),
                (StartMenuWidth.Fill, "TaskbarPage_StartMenuWidthFill"),
                (StartMenuWidth.Custom, "TaskbarPage_StartMenuWidthCustom"),
            ],
            [
                Setting.Magnitude(
                    "TaskbarPage_StartMenuCustomWidthCard",
                    () => StartMenuCustomWidth,
                    value => StartMenuCustomWidth = TaskbarCustomization.StartMenuWidthRange.Clamp((int)Math.Round(value)),
                    new MagnitudeArgs(
                        TaskbarCustomization.StartMenuWidthRange.Minimum,
                        TaskbarCustomization.StartMenuWidthRange.Maximum,
                        Unit: "px", Integer: true),
                    visibleWhen: () => StartMenuWidth == StartMenuWidth.Custom,
                    defaultValue: () => new TaskbarSettings().StartMenuCustomWidth),
            ],
            enabledWhen: () => IsSupported,
            defaultValue: () => new TaskbarSettings().StartMenuWidth,
            advisory: () => ProblemAdvisory(TaskbarPart.StartMenuWidth)),
        Setting.Toggle(
            "TaskbarPage_WindowsKeyShowsTaskbarCard",
            () => WindowsKeyShowsTaskbar,
            value => WindowsKeyShowsTaskbar = value,
            defaultValue: () => new TaskbarSettings().WindowsKeyShowsTaskbar),
    ];

    private string? TrayAdvisory() =>
        TrayMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    internal string? TrayMessageKey
    {
        get
        {
            if (_tray.LastOutcome is null or TrayOutcome.Applied) return null;
            return ShowAllTrayIcons ? "TaskbarPage_TrayFailedOn" : "TaskbarPage_TrayFailedOff";
        }
    }

    private string? CompactTrayAdvisory() =>
        CompactTrayMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    internal string? CompactTrayMessageKey
    {
        get
        {
            if (!CompactTray) return null;
            return _isBarVertical() ? ProblemKey(TaskbarPart.CompactTray) : HorizontalBarKey;
        }
    }

    private string? CompactTaskButtonsAdvisory() =>
        CompactTaskButtonsMessageKey is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    internal string? CompactTaskButtonsMessageKey
    {
        get
        {
            if (!CompactTaskButtons) return null;
            return _isBarVertical() ? ProblemKey(TaskbarPart.CompactTaskButtons) : HorizontalBarKey;
        }
    }

    private string? ProblemAdvisory(TaskbarPart part) =>
        ProblemKey(part) is { } key ? Loc.GetFromOptional(TaskbarSettingsModule.ResourceLibrary, key) : null;

    internal string? ProblemKey(TaskbarPart part)
    {
        bool on = part switch
        {
            TaskbarPart.Background => Background != TaskbarBackground.Native,
            TaskbarPart.BarThickness => CustomBarThickness,
            TaskbarPart.CompactTray => CompactTray,
            TaskbarPart.CompactTaskButtons => CompactTaskButtons,
            TaskbarPart.CompactClock => CompactClock,
            TaskbarPart.Thumbnails => LargerThumbnails,
            TaskbarPart.StartMenuHeight => StartMenuFullHeight,
            TaskbarPart.StartMenuWidth => StartMenuWidth != StartMenuWidth.Native,
            _ => false,
        };
        if (!on || !_customizer.Problems.TryGetValue(part, out TaskbarProblem problem)) return null;

        return problem switch
        {
            TaskbarProblem.NotApplied => ProblemNotAppliedKey,
            TaskbarProblem.Contested => ProblemContestedKey,
            TaskbarProblem.NeedsDownload => ProblemNeedsDownloadKey,
            _ => ProblemErrorKey,
        };
    }
}
