using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.App;

public partial class App
{
    private static void ReportCrashDumpCapture()
    {
        string? enabled = Environment.GetEnvironmentVariable(CrashDumpCapture.EnableVariable);
        if (CrashDumpCapture.Decide(enabled) == CrashDumpCapture.Decision.AlreadyArmed)
        {
            DeckleAppSource.Log.CrashDumpCaptureArmed();
            DeckleAppSource.Log.CrashDumpCaptureArmedDetail(
                AppPaths.CrashDumpsDirectory,
                Environment.GetEnvironmentVariable(CrashDumpCapture.TypeVariable) ?? "(unset)",
                CrashDumpCapture.RetainedDumps);
        }
        else
        {
            DeckleAppSource.Log.CrashDumpCaptureOff();
            DeckleAppSource.Log.CrashDumpCaptureOffDetail(CrashDumpCapture.EnableVariable, enabled ?? "(unset)");
        }

        if (CrashSupervisor.FollowsCrash is { } crash)
        {
            DeckleAppSource.Log.CrashRelaunched($"0x{crash.ExitCode:X8}", crash.Relaunch, CrashRelaunchPolicy.MaxRelaunches);
        }

        if (_residentMutexAbandoned)
            DeckleAppSource.Log.ResidentMutexAbandoned();

        var kept = CrashDumpCapture.Prune(AppPaths.CrashDumpsDirectory);
        if (kept.Count == 0) return;

        DeckleAppSource.Log.CrashDumpFound();
        foreach (var dump in kept)
            DeckleAppSource.Log.CrashDumpFoundDetail(dump.FullName, dump.Length, dump.LastWriteTime.ToString("O"));
    }
}
