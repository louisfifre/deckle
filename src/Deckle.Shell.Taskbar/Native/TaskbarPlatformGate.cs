using System.Runtime.InteropServices;

namespace Deckle.Shell.Taskbar;

public enum TaskbarSupport
{
    Supported,
    WindowsTooOld,
    UnsupportedArchitecture,
}

public static class TaskbarPlatformGate
{
    public const int FirstSupportedBuild = 22000;

    public static TaskbarSupport Evaluate(bool isWindowsBuildSupported, Architecture osArchitecture)
    {
        if (osArchitecture == Architecture.Arm64) return TaskbarSupport.UnsupportedArchitecture;
        return isWindowsBuildSupported ? TaskbarSupport.Supported : TaskbarSupport.WindowsTooOld;
    }

    private static readonly Lazy<TaskbarSupport> _current = new(() => Evaluate(
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, FirstSupportedBuild),
        RuntimeInformation.OSArchitecture));

    public static TaskbarSupport Current => _current.Value;

    public static string? MessageKey(TaskbarSupport support) => support switch
    {
        TaskbarSupport.WindowsTooOld => "TaskbarPage_UnsupportedWindows",
        TaskbarSupport.UnsupportedArchitecture => "TaskbarPage_UnsupportedArchitecture",
        _ => null,
    };

    public static string? LogReason(TaskbarSupport support) => support switch
    {
        TaskbarSupport.WindowsTooOld => "windows_before_11",
        TaskbarSupport.UnsupportedArchitecture => "arm64",
        _ => null,
    };
}
