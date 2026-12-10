namespace Deckle.Shell.Taskbar;

/// <summary>What the background of Windows' own apps is drawn as.</summary>
public enum WindowsAppBackground
{
    /// <summary>Each app's own background (Mica in Settings); Deckle leaves it alone.</summary>
    Native,

    /// <summary>What lies behind the window, blurred and tinted.</summary>
    Acrylic,
}
