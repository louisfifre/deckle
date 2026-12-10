using System.Globalization;

namespace Deckle.Shell.Taskbar;

// What Deckle wants the taskbar to look like, in the terms of a person and not
// of XAML: the input of TaskbarDocumentBuilder, which turns it into the rules
// and behaviors the injected engine applies. From maps the settings page onto it.
internal sealed record TaskbarCustomization
{
    /// <summary>The bar's background. Native leaves Explorer's acrylic alone.</summary>
    public TaskbarBackground Background { get; init; } = TaskbarBackground.Native;

    /// <summary>
    /// The bar's thickness in effective pixels, on any edge; null leaves
    /// Explorer's. Not a XAML rule: the engine makes the function Explorer asks
    /// for it return this value (TaskbarDocumentBuilder.FrameSizeSymbol).
    /// </summary>
    public int? BarThickness { get; init; }

    /// <summary>
    /// The distance, in pixels, between two notification icons on a vertical bar;
    /// null leaves Explorer's 32. The rules assume a vertical bar: on a horizontal
    /// one the tray is laid out the other way and these rules would be wrong.
    /// </summary>
    public int? TrayIconPitch { get; init; }

    /// <summary>
    /// Brings the quick-settings group (network, volume, battery) and the system
    /// icons beside the tray (microphone or location in use) to the same pitch as
    /// the tray icons, <see cref="TrayIconPitch"/> or <see cref="DefaultCompactPitch"/>
    /// when that is not set.
    /// </summary>
    public bool TightenQuickSettings { get; init; }

    /// <summary>
    /// The height of an app button, of Start and of Task view on a vertical bar;
    /// null leaves Explorer's (32 for an app, 43 for Start in Small mode).
    /// </summary>
    public int? TaskButtonPitch { get; init; }

    /// <summary>The clock's lines and styles; null leaves Explorer's clock alone.</summary>
    public ClockCustomization? Clock { get; init; }

    /// <summary>
    /// Takes away the empty band the clock's button keeps above and below the
    /// stacked lines, leaving a small gap above it to set the clock apart from
    /// the icons. Vertical bar only.
    /// </summary>
    public bool TightenClockButton { get; init; }

    /// <summary>The box the hover thumbnails grow to fit; null leaves Explorer's size.</summary>
    public ThumbnailBox? Thumbnails { get; init; }

    /// <summary>
    /// The Start menu; null leaves Windows' own. It lives in another process
    /// than the rest, so it has its own document (TaskbarDocumentBuilder.BuildStartMenu).
    /// </summary>
    public StartMenuCustomization? StartMenu { get; init; }

    /// <summary>Whether anything here lives in explorer, which is where the taskbar host is needed.</summary>
    public bool CustomizesExplorer =>
        Background != TaskbarBackground.Native || BarThickness is not null || TrayIconPitch is not null || TightenQuickSettings
        || TaskButtonPitch is not null || Clock is not null || TightenClockButton || Thumbnails is not null;

    /// <summary>Whether anything here lives in the Start menu process.</summary>
    public bool CustomizesStartMenu => StartMenu is { IsEmpty: false };

    /// <summary>
    /// Windows' own apps; null leaves each its own look. Each app is a process
    /// of its own, with its own document (TaskbarDocumentBuilder.BuildSettingsApp).
    /// </summary>
    public WindowsAppCustomization? WindowsApps { get; init; }

    /// <summary>Whether anything here lives in an app of Windows.</summary>
    public bool CustomizesWindowsApps => WindowsApps is not null;

    /// <summary>
    /// What the settings ask for on this taskbar. The compact tray, the compact
    /// app buttons and the clock button's tightening are only carried to a
    /// vertical bar: their rules (a row of the pitch, a tightened stack) are
    /// written for the column layout, and on a horizontal bar the items run the
    /// other way. A pitch read from the file is held to its range: a value
    /// written by hand cannot squash an icon to nothing.
    /// </summary>
    public static TaskbarCustomization From(TaskbarSettings settings, bool verticalBar) =>
        From(settings, verticalBar, CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);

    /// <inheritdoc cref="From(TaskbarSettings, bool)"/>
    /// <param name="names">The language of the clock's month and day names.</param>
    /// <param name="regional">The regional format, which decides 12 or 24 hours.</param>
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
        WindowsApps = settings.WindowsAppBackground == WindowsAppBackground.Acrylic
            ? new WindowsAppCustomization(settings.KeepBlurOnInactiveWindows)
            : null,
    };

    // Null when the Start menu is left to Windows. A custom width read from the
    // file is held to the page's range, like a pitch.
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

    /// <summary>
    /// The thickness the page starts at, two thirds of Explorer's 48: a 16 px
    /// icon with 8 px on each side.
    /// </summary>
    public const int DefaultBarThickness = 32;

    /// <summary>
    /// A thickness: from 24, a 16 px icon with 4 px on each side, to 72, the
    /// height of a Large-mode bar at the bottom of the screen.
    /// </summary>
    public static PixelRange BarThicknessRange { get; } = new(24, 72);

    /// <summary>
    /// The custom width the page starts at: narrower than Windows' own 834, so
    /// choosing a width shows at once what it does.
    /// </summary>
    public const int DefaultStartMenuWidth = 640;

    /// <summary>
    /// A custom Start menu width: from 320, below which the pinned grid keeps
    /// one or two columns, to 1920, a full HD screen's width (wider is what Fill
    /// is for). The span gives the slider a grain of 50. Whatever the value, the
    /// engine holds the menu to the screen it opens on.
    /// </summary>
    public static PixelRange StartMenuWidthRange { get; } = new(320, 1920);

    /// <summary>
    /// The pitch everything compact starts at: a tray icon, a quick-settings icon,
    /// an app button. One value, so the column reads as one rhythm from top to
    /// bottom until the person sets the two apart.
    /// </summary>
    public const int DefaultCompactPitch = 24;

    /// <summary>
    /// A tray icon's pitch: from 16, the icon itself with no room around it, to
    /// 40, beyond Explorer's own 32.
    /// </summary>
    public static PixelRange TrayPitchRange { get; } = new(16, 40);

    /// <summary>
    /// An app button's height: from 20, the 16 px icon with 2 px above and below
    /// (Start's padding goes to 0 there), to 48, the height of a Large-mode button.
    /// </summary>
    public static PixelRange TaskButtonPitchRange { get; } = new(20, 48);
}

/// <summary>The bounds of a size in effective pixels: what the page offers, and what a value read from the file is held to.</summary>
internal readonly record struct PixelRange(int Minimum, int Maximum)
{
    public int Clamp(int value) => Math.Clamp(value, Minimum, Maximum);
}

/// <summary>What Deckle wants the Start menu to look like.</summary>
internal sealed record StartMenuCustomization
{
    /// <summary>
    /// The menu is as high as the screen it opens on, with the same gap above and
    /// below it, at any scale. Windows caps the menu at 750 effective pixels.
    /// </summary>
    public bool FullHeight { get; init; }

    /// <summary>The menu's width; null leaves Windows' own.</summary>
    public StartMenuWidthRequest? Width { get; init; }

    /// <summary>Whether this asks nothing of the Start menu.</summary>
    public bool IsEmpty => !FullHeight && Width is null;
}

/// <summary>
/// What Deckle wants Windows' own apps to look like: what lies behind each
/// window, blurred and tinted, in place of the app's own background.
/// </summary>
/// <param name="KeepBlurWhenInactive">
/// The blur stays on a window that lost the focus; false turns it to a flat
/// colour there, as Windows' own materials do.
/// </param>
internal sealed record WindowsAppCustomization(bool KeepBlurWhenInactive);

/// <summary>
/// A Start menu width: all the screen allows (Fill), or a value in effective
/// pixels, the panel the person sees. The engine holds either to the screen the
/// menu opens on, which only it can measure.
/// </summary>
internal readonly record struct StartMenuWidthRequest(bool IsFill, int Value)
{
    public static StartMenuWidthRequest Fill { get; } = new(true, 0);

    public static StartMenuWidthRequest Of(int value) => new(false, value);
}

/// <summary>
/// The box, in effective pixels, a hover thumbnail grows to fit. Each thumbnail
/// keeps its window's ratio: a wide window meets <paramref name="MaxWidth"/>, a
/// tall one <paramref name="MaxHeight"/>. Either orientation of the bar.
/// </summary>
internal sealed record ThumbnailBox(double MaxWidth, double MaxHeight);

internal enum ClockLineKind
{
    Date,
    Time,
}

/// <summary>One line of the clock: a date or time picture as Windows reads it ("MMM.", "dd", "ddd", "HH", "mm").</summary>
internal readonly record struct ClockLine(ClockLineKind Kind, string Format)
{
    public static ClockLine Date(string format) => new(ClockLineKind.Date, format);
    public static ClockLine Time(string format) => new(ClockLineKind.Time, format);
}

/// <summary>
/// How one of the clock's two TextBlocks is drawn. A null weight, color or line
/// height keeps Explorer's own. Size and line height are in effective pixels,
/// weight a XAML FontWeight name (Medium, SemiBold), color a XAML color (#C8C8C8).
/// A line height is held exactly (BlockLineHeight): the font's own leading would
/// leave about a third of the size between two stacked lines.
///
/// There is no alignment: on a vertical bar Explorer already centers both blocks
/// (a visual state sets it), and a rule cannot hold or give back a value that a
/// visual state owns.
/// </summary>
internal sealed record ClockTextStyle(double FontSize, string? FontWeight = null, string? Color = null, double? LineHeight = null);

/// <summary>
/// The clock as stacked lines. The taskbar clock is two TextBlocks, the upper one
/// first; each shows a number of lines Deckle formats itself, in <see cref="Locale"/>
/// and not in the user's.
/// </summary>
internal sealed record ClockCustomization(
    IReadOnlyList<ClockLine> UpperLines,
    IReadOnlyList<ClockLine> LowerLines,
    ClockTextStyle UpperStyle,
    ClockTextStyle LowerStyle,
    int LineSpacing,
    string Locale = "en-US")
{
    /// <summary>
    /// The clock Louis had with Windhawk's taskbar-clock-customization: "MMM." "dd"
    /// "ddd" small and grey above "HH" "mm" large and medium weight, 4 px between
    /// the two blocks, all in English. Values from that mod's settings (TopLine,
    /// BottomLine, TimeStyle, DateStyle, TextSpacing). The line heights, a little
    /// above each size, close the stack up (81 px tall instead of 100 with the
    /// font's own leading, measured on the live bar on 2026-11-10).
    /// </summary>
    public static ClockCustomization DateAboveTime { get; } = new(
        UpperLines: [ClockLine.Date("MMM."), ClockLine.Date("dd"), ClockLine.Date("ddd")],
        LowerLines: [ClockLine.Time("HH"), ClockLine.Time("mm")],
        UpperStyle: new ClockTextStyle(FontSize: 12, Color: "#C8C8C8", LineHeight: 13),
        LowerStyle: new ClockTextStyle(FontSize: 18, FontWeight: "Medium", LineHeight: 19),
        LineSpacing: 4);

    /// <summary>
    /// The same stack in the person's own language: month and day names from
    /// <paramref name="names"/> (the display language, which Windows reads the
    /// clock's names in), and a 12 or 24 hour clock from the time pattern of
    /// <paramref name="regional"/> (the regional format, where a person sets 12/24 h).
    /// The upper line keeps Explorer's own color, which follows the theme; the
    /// fixed grey of <see cref="DateAboveTime"/> is dim on a light bar.
    /// </summary>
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
