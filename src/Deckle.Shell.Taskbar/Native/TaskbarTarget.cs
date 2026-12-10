namespace Deckle.Shell.Taskbar;

// A process the native engine is injected into. The engine is one DLL, and each
// target process gets its own copy of it, its own settings document and its own
// pipe, so the taskbar (explorer), the Start menu (StartMenuExperienceHost) and
// an app of Windows are customized independently.
internal sealed record TaskbarTarget(TaskbarTargetKind Kind, string ProcessName, bool Packaged)
{
    /// <summary>The taskbar and the tray: explorer.exe, reached through the window hook on Shell_TrayWnd.</summary>
    public static TaskbarTarget Explorer { get; } = new(TaskbarTargetKind.Explorer, "explorer", Packaged: false);

    /// <summary>
    /// The Start menu: StartMenuExperienceHost.exe, a packaged process whose window sits in a
    /// band EnumWindows does not list, so it is reached through a thread hook and needs the DLL
    /// file and the pipe opened to ALL APPLICATION PACKAGES.
    /// </summary>
    public static TaskbarTarget StartMenu { get; } = new(TaskbarTargetKind.StartMenu, "StartMenuExperienceHost", Packaged: true);

    /// <summary>
    /// Windows' Settings app: SystemSettings.exe, a packaged app on the same XAML stack as
    /// the taskbar. Its process lives only while its window is open (seen on build 26100:
    /// closing the window ends it within a second).
    /// </summary>
    public static TaskbarTarget SettingsApp { get; } = App("SystemSettings");

    /// <summary>A packaged app of Windows, by its process name, reached the way the Start menu host is.</summary>
    public static TaskbarTarget App(string processName) => new(TaskbarTargetKind.App, processName, Packaged: true);

    /// <summary>
    /// The process whose window comes forward when a packaged app is opened: Windows frames
    /// every such app in a window of this host, shown before the app's own process is born.
    /// </summary>
    public const string AppFrameProcessName = "ApplicationFrameHost";

    /// <summary>
    /// Where the engine gets this process's elements. An app is read from its windows:
    /// XAML Diagnostics, which the taskbar and the Start menu need, make the Settings app
    /// fail fast on one of its pages (native xamldiag/window_roots.h).
    /// </summary>
    public TaskbarElementSource ElementSource => Kind == TaskbarTargetKind.App
        ? TaskbarElementSource.WindowRoots
        : TaskbarElementSource.TreeWatcher;

    /// <summary>The target as the log spells it: explorer, start_menu, or an app's process name.</summary>
    public string LogName => Kind switch
    {
        TaskbarTargetKind.Explorer => "explorer",
        TaskbarTargetKind.StartMenu => "start_menu",
        _ => ProcessName,
    };

    /// <summary>
    /// The pipe's name without the \\.\pipe\ prefix; the DLL computes the same (util.cpp PipeName).
    /// A side instance (the development console) appends its name, which the DLL reads from
    /// the instance file beside its copy (VersionedNativeCopy.WriteInstance).
    /// </summary>
    public string PipeName(int sessionId, string? instance = null)
    {
        string name = Kind == TaskbarTargetKind.Explorer
            ? $"Deckle.Taskbar.{sessionId}"
            : $"Deckle.Taskbar.{sessionId}.{ProcessName}";
        return string.IsNullOrEmpty(instance) ? name : $"{name}.{instance}";
    }
}

// Where the engine gets the elements its rules apply to. The value travels to
// the DLL as the wParam of the inject message: it must spell native engine.h,
// ElementSource.
internal enum TaskbarElementSource
{
    /// <summary>XAML Diagnostics report every element of every tree as it is added.</summary>
    TreeWatcher = 0,

    /// <summary>The engine reads the top of each window from its content; XAML Diagnostics never enter the process.</summary>
    WindowRoots = 1,
}

internal enum TaskbarTargetKind
{
    Explorer,
    StartMenu,

    /// <summary>
    /// An app the person opens and closes. Its process is absent most of the time, which is
    /// no fault, and its end is the person closing a window, not a crash.
    /// </summary>
    App,
}
