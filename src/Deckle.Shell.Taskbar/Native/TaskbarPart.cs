namespace Deckle.Shell.Taskbar;

public enum TaskbarPart
{
    Background,
    BarThickness,
    CompactTray,
    CompactTaskButtons,
    CompactClock,
    Thumbnails,
    StartMenuHeight,
    StartMenuWidth,
}

internal static class TaskbarPartProcess
{
    public static bool IsStartMenu(this TaskbarPart part) =>
        part is TaskbarPart.StartMenuHeight or TaskbarPart.StartMenuWidth;
}
