using System.Globalization;

namespace Deckle.Shell.Taskbar;

internal sealed record TaskbarCustomization
{
    public TaskbarBackground Background { get; init; } = TaskbarBackground.Native;

    public int? BarThickness { get; init; }

    public int? TrayIconPitch { get; init; }

    public bool TightenQuickSettings { get; init; }

    public int? TaskButtonPitch { get; init; }

    public ClockCustomization? Clock { get; init; }

    public bool TightenClockButton { get; init; }

    public ThumbnailBox? Thumbnails { get; init; }

    public StartMenuCustomization? StartMenu { get; init; }

    public bool CustomizesExplorer =>
        Background != TaskbarBackground.Native || BarThickness is not null || TrayIconPitch is not null || TightenQuickSettings
        || TaskButtonPitch is not null || Clock is not null || TightenClockButton || Thumbnails is not null;

    public bool CustomizesStartMenu => StartMenu is { IsEmpty: false };

    public static TaskbarCustomization From(TaskbarSettings settings, bool verticalBar) =>
        From(settings, verticalBar, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);

    public static TaskbarCustomization From(TaskbarSettings settings, bool verticalBar, CultureInfo names, CultureInfo regional) => new()
    {
        Background = settings.Background,
        BarThickness = settings.CustomBarThickness ? BarThicknessRange.Clamp(settings.BarThickness) : null,
        TrayIconPitch = settings.CompactTray && verticalBar ? TrayPitchRange.Clamp(settings.TrayIconPitch) : null,
        TightenQuickSettings = settings.CompactTray && verticalBar,
        TaskButtonPitch = settings.CompactTaskButtons && verticalBar ? TaskButtonPitchRange.Clamp(settings.TaskButtonPitch) : null,
        Clock = settings.CompactClock ? ClockCustomization.ForCulture(names, regional) : null,
        TightenClockButton = settings.CompactClock && verticalBar,
        Thumbnails = settings.LargerThumbnails ? new ThumbnailBox(settings.ThumbnailMaxWidth, settings.ThumbnailMaxHeight) : null,
        StartMenu = StartMenuFrom(settings),
    };

    private static StartMenuCustomization? StartMenuFrom(TaskbarSettings settings)
    {
        var startMenu = new StartMenuCustomization
        {
            FullHeight = settings.StartMenuFullHeight,
            Width = settings.StartMenuWidth switch
            {
                StartMenuWidth.Fill => StartMenuWidthRequest.Fill,
                StartMenuWidth.Custom => StartMenuWidthRequest.Of(StartMenuWidthRange.Clamp(settings.StartMenuCustomWidth)),
                _ => null,
            },
        };
        return startMenu.IsEmpty ? null : startMenu;
    }

    public const int DefaultBarThickness = 32;

    public static PixelRange BarThicknessRange { get; } = new(24, 72);

    public const int DefaultStartMenuWidth = 640;

    public static PixelRange StartMenuWidthRange { get; } = new(320, 1920);

    public const int DefaultCompactPitch = 24;

    public static PixelRange TrayPitchRange { get; } = new(16, 40);

    public static PixelRange TaskButtonPitchRange { get; } = new(20, 48);
}

internal readonly record struct PixelRange(int Minimum, int Maximum)
{
    public int Clamp(int value) => Math.Clamp(value, Minimum, Maximum);
}

internal sealed record StartMenuCustomization
{
    // Windows caps the taskbar menu at 750 effective pixels.
    public bool FullHeight { get; init; }

    public StartMenuWidthRequest? Width { get; init; }

    public bool IsEmpty => !FullHeight && Width is null;
}

internal readonly record struct StartMenuWidthRequest(bool IsFill, int Value)
{
    public static StartMenuWidthRequest Fill { get; } = new(true, 0);

    public static StartMenuWidthRequest Of(int value) => new(false, value);
}

internal sealed record ThumbnailBox(double MaxWidth, double MaxHeight);

internal enum ClockLineKind
{
    Date,
    Time,
}

internal readonly record struct ClockLine(ClockLineKind Kind, string Format)
{
    public static ClockLine Date(string format) => new(ClockLineKind.Date, format);
    public static ClockLine Time(string format) => new(ClockLineKind.Time, format);
}

// On a vertical bar Explorer centers the clock blocks in a visual state, and a rule cannot hold a value a visual state owns.
internal sealed record ClockTextStyle(double FontSize, string? FontWeight = null, string? Color = null, double? LineHeight = null);

internal sealed record ClockCustomization(
    IReadOnlyList<ClockLine> UpperLines,
    IReadOnlyList<ClockLine> LowerLines,
    ClockTextStyle UpperStyle,
    ClockTextStyle LowerStyle,
    int LineSpacing,
    string Locale = "en-US")
{
    public static ClockCustomization DateAboveTime { get; } = new(
        UpperLines: [ClockLine.Date("MMM."), ClockLine.Date("dd"), ClockLine.Date("ddd")],
        LowerLines: [ClockLine.Time("HH"), ClockLine.Time("mm")],
        UpperStyle: new ClockTextStyle(FontSize: 12, Color: "#C8C8C8", LineHeight: 13),
        LowerStyle: new ClockTextStyle(FontSize: 18, FontWeight: "Medium", LineHeight: 19),
        LineSpacing: 4);

    public static ClockCustomization ForCulture(CultureInfo names, CultureInfo regional)
    {
        bool twelveHour = regional.DateTimeFormat.ShortTimePattern.Contains('h');
        return DateAboveTime with
        {
            UpperLines = [ClockLine.Date("MMM"), ClockLine.Date("dd"), ClockLine.Date("ddd")],
            LowerLines = [ClockLine.Time(twelveHour ? "hh" : "HH"), ClockLine.Time("mm")],
            UpperStyle = DateAboveTime.UpperStyle with { Color = null },
            Locale = names.Name.Length == 0 ? "en-US" : names.Name,
        };
    }
}
