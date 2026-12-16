namespace Deckle.Shell.Taskbar;

public sealed class TaskbarSettings
{
    public bool ShowAllTrayIcons { get; set; } = false;

    public TaskbarBackground Background { get; set; } = TaskbarBackground.Native;

    public bool CustomBarThickness { get; set; } = false;

    public int BarThickness { get; set; } = TaskbarCustomization.DefaultBarThickness;

    public bool CompactTray { get; set; } = false;

    public int TrayIconPitch { get; set; } = TaskbarCustomization.DefaultCompactPitch;

    public bool CompactTaskButtons { get; set; } = false;

    public int TaskButtonPitch { get; set; } = TaskbarCustomization.DefaultCompactPitch;

    public bool CompactClock { get; set; } = false;

    public bool LargerThumbnails { get; set; } = false;

    public double ThumbnailMaxWidth { get; set; } = 640;

    public double ThumbnailMaxHeight { get; set; } = 330;

    public bool StartMenuFullHeight { get; set; } = false;

    public StartMenuWidth StartMenuWidth { get; set; } = StartMenuWidth.Native;

    public int StartMenuCustomWidth { get; set; } = TaskbarCustomization.DefaultStartMenuWidth;

    public bool WindowsKeyShowsTaskbar { get; set; } = false;
}
