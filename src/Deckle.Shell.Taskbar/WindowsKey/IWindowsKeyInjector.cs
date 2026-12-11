namespace Deckle.Shell.Taskbar;

public interface IWindowsKeyInjector
{
    bool SuppressStart();

    bool FocusTaskbar();

    int LastWin32Error { get; }
}
