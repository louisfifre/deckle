using System.Diagnostics;
using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.App;

internal static class CrashSupervisor
{
    internal static (uint ExitCode, int Relaunch)? FollowsCrash { get; private set; }

    internal static bool Supervised { get; private set; }

    private const string SupervisorFileName = "supervisor.txt";

    internal static bool TryRun(string[] args)
    {
        if (App.IsTransactionalMode(args)) return false;

        if (App.IsSelfCheckMode(args)) return false;

        if (Environment.GetEnvironmentVariable(CrashRelaunchPolicy.SupervisedVariable) is not null)
        {
            BecomeSupervisedChild();
            return false;
        }

        if (Debugger.IsAttached) return false;

        string? exePath = Environment.ProcessPath;
        if (exePath is null) return false;

        return Supervise(exePath, args);
    }

    private static void BecomeSupervisedChild()
    {
        string? afterCrash = Environment.GetEnvironmentVariable(CrashRelaunchPolicy.AfterCrashVariable);
        Environment.SetEnvironmentVariable(CrashRelaunchPolicy.SupervisedVariable, null);
        Environment.SetEnvironmentVariable(CrashRelaunchPolicy.AfterCrashVariable, null);
        Supervised = true;

        if (CrashRelaunchPolicy.TryParseAfterCrash(afterCrash, out uint code, out int relaunch))
            FollowsCrash = (code, relaunch);
    }

    private static bool Supervise(string exePath, string[] args)
    {
        bool started = false;
        try
        {
            if (CrashDumpCapture.Decide(Environment.GetEnvironmentVariable(CrashDumpCapture.EnableVariable))
                == CrashDumpCapture.Decision.ArmAndRelaunch)
            {
                Directory.CreateDirectory(AppPaths.CrashDumpsDirectory);
                foreach (var (name, value) in CrashDumpCapture.Variables(AppPaths.CrashDumpsDirectory))
                    Environment.SetEnvironmentVariable(name, value);
            }
            Environment.SetEnvironmentVariable(CrashRelaunchPolicy.SupervisedVariable, "1");

            int relaunches = 0;
            string? afterCrash = null;
            while (true)
            {
                Environment.SetEnvironmentVariable(CrashRelaunchPolicy.AfterCrashVariable, afterCrash);

                using Process child = StartChild(exePath, args)
                    ?? throw new InvalidOperationException("Process.Start returned no process.");
                started = true;

                string workId = WorkId.Next();
                Note($"child started | {WorkId.FieldName}={workId} | child_pid={child.Id} | relaunch={relaunches}");

                child.WaitForExit();
                int exitCode = child.ExitCode;

                bool crashed = CrashRelaunchPolicy.IsCrash(exitCode);
                Note($"child ended | {WorkId.FieldName}={workId} | child_pid={child.Id} | exit_code=0x{(uint)exitCode:X8} | outcome={(crashed ? "crash" : "exit")}");
                if (!crashed) return true;

                Thread.Sleep(CrashRelaunchPolicy.RelaunchDelay);

                if (IsSessionEnding())
                {
                    Note("no relaunch | reason=session_ending");
                    return true;
                }
                if (!CrashRelaunchPolicy.MayRelaunch(relaunches))
                {
                    Note($"gave up | reason=relaunch_budget_spent | relaunches={relaunches} | max_relaunches={CrashRelaunchPolicy.MaxRelaunches}");
                    return true;
                }

                relaunches++;
                afterCrash = CrashRelaunchPolicy.FormatAfterCrash(exitCode, relaunches);
                Note($"relaunching | relaunch={relaunches} | max_relaunches={CrashRelaunchPolicy.MaxRelaunches}");
            }
        }
        catch (Exception ex)
        {
            Note($"child start failed | ex_type={ExceptionTypeName.Of(ex)} | ex_message={ex.Message} | outcome={(started ? "launcher_stops" : "runs_deckle_itself")}");
            if (started) return true;
            Environment.SetEnvironmentVariable(CrashRelaunchPolicy.SupervisedVariable, null);
            Environment.SetEnvironmentVariable(CrashRelaunchPolicy.AfterCrashVariable, null);
            foreach (var name in CrashDumpCapture.Variables(AppPaths.CrashDumpsDirectory).Keys)
                Environment.SetEnvironmentVariable(name, null);
            return false;
        }
    }

    private static Process? StartChild(string exePath, string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? "",
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);
        return Process.Start(psi);
    }

    private static void Note(string line)
        => NoteFile.Append(
            Path.Combine(AppPaths.DiagnosticsDirectory, SupervisorFileName),
            $"launcher_pid={Environment.ProcessId} | {line}",
            DateTimeOffset.Now);

    private static bool IsSessionEnding() => GetSystemMetrics(SmShuttingDown) != 0;

    private const int SmShuttingDown = 0x2000;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
}
