using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed record RunningApp(
    string DisplayName,
    string WindowTitle,
    string ProcessName,
    string? ExecutablePath);

internal static class RunningApps
{
    public static IReadOnlyList<RunningApp> Enumerate()
    {
        int self = Environment.ProcessId;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var apps = new List<RunningApp>();

        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == self || process.MainWindowHandle == 0) continue;

                    string name = process.ProcessName;
                    string? path = ProcessNativeMethods.TryGetImagePath(process.Id);

                    if (!seen.Add(path ?? name)) continue;

                    string title = process.MainWindowTitle;
                    apps.Add(new RunningApp(
                        AppDisplayName.For(path, title, name), title, name, path));
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    DeckleOrchestrationSource.Log.ProcessQuerySkipped(
                        "running_apps", process.Id, ExceptionTypeName.Of(ex), ex.Message);
                }
            }
        }

        apps.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.DisplayName, b.DisplayName));
        return apps;
    }
}
