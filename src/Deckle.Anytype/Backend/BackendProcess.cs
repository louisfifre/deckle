using System.Diagnostics;
using System.IO;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

internal interface IBackendProcess : IDisposable
{
    int Id { get; }
    string ExecutablePath { get; }
    DateTimeOffset? StartedAt { get; }
    bool HasExited { get; }
    int? ExitCode { get; }
    Task WaitForExitAsync(CancellationToken ct);
    bool TryTerminate(out string exType, out string exMessage);
}

internal interface IBackendProcessHost
{
    IReadOnlyList<IBackendProcess> FindRunning(IReadOnlyCollection<string> executablePaths);
    IBackendProcess? Open(int processId);
    IBackendProcess? Spawn(BackendProcessSpec spec, bool inRestart);
}

internal sealed class BackendProcessHost : IBackendProcessHost
{
    public IReadOnlyList<IBackendProcess> FindRunning(IReadOnlyCollection<string> executablePaths)
    {
        var expected = executablePaths
            .Select(Path.GetFullPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = expected
            .Select(path => Path.GetFileNameWithoutExtension(path)!)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var found = new List<IBackendProcess>();
        var seen = new HashSet<int>();

        foreach (string name in names)
        {
            foreach (Process candidate in Process.GetProcessesByName(name))
            {
                if (!seen.Add(candidate.Id))
                {
                    candidate.Dispose();
                    continue;
                }

                try
                {
                    string? path = candidate.MainModule?.FileName;
                    if (path is not null && expected.Contains(Path.GetFullPath(path)))
                    {
                        found.Add(new BackendProcess(candidate, path));
                        continue;
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    DeckleAnytypeSource.Log.BackendProcessQueryFailed(
                        candidate.Id, "find_running", ExceptionTypeName.Of(ex), ex.Message);
                }

                candidate.Dispose();
            }
        }

        return found;
    }

    public IBackendProcess? Open(int processId)
    {
        try
        {
            Process process = Process.GetProcessById(processId);
            string? path = process.MainModule?.FileName;
            if (path is null)
            {
                process.Dispose();
                return null;
            }
            return new BackendProcess(process, path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            DeckleAnytypeSource.Log.BackendProcessQueryFailed(
                processId, "open", ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    public IBackendProcess? Spawn(BackendProcessSpec spec, bool inRestart)
    {
        ArgumentNullException.ThrowIfNull(spec);
        try
        {
            Process? process = Process.Start(new ProcessStartInfo
            {
                FileName         = spec.ExecutablePath,
                Arguments        = spec.Arguments,
                UseShellExecute  = false,
                CreateNoWindow   = true,
                WorkingDirectory = Path.GetDirectoryName(spec.ExecutablePath) ?? string.Empty,
            });
            if (process is null)
            {
                ReportSpawnFailed(inRestart, "start_returned_null", "", "", spec);
                return null;
            }
            return new BackendProcess(process, spec.ExecutablePath);
        }
        catch (Exception ex)
        {
            ReportSpawnFailed(inRestart, "exception", ExceptionTypeName.Of(ex), ex.Message, spec);
            return null;
        }
    }

    private static void ReportSpawnFailed(
        bool inRestart, string reason, string exType, string exMessage, BackendProcessSpec spec)
    {
        if (inRestart)
            DeckleAnytypeSource.Log.BackendRestartAttemptSpawnFailed(reason, exType, exMessage);
        else
            DeckleAnytypeSource.Log.BackendSpawnFailed(reason, exType, exMessage);
        DeckleAnytypeSource.Log.BackendSpawnFailedDetail(spec.ExecutablePath);
    }
}

internal readonly record struct BackendExit(double? UptimeSeconds, int? ExitCode);

internal static class BackendProcessReport
{
    internal static BackendExit Stopped(IBackendProcess process, string workId)
    {
        BackendExit exit = Read(process);
        DeckleAnytypeSource.Log.BackendStopped(
            process.Id, exit.ExitCode ?? 0, exit.ExitCode.HasValue,
            exit.UptimeSeconds ?? 0, workId, exit.UptimeSeconds.HasValue);
        return exit;
    }

    internal static BackendExit AttemptStopped(IBackendProcess process, string workId)
    {
        BackendExit exit = Read(process);
        DeckleAnytypeSource.Log.BackendRestartAttemptStopped(
            process.Id, exit.ExitCode ?? 0, exit.ExitCode.HasValue,
            exit.UptimeSeconds ?? 0, workId, exit.UptimeSeconds.HasValue);
        return exit;
    }

    private static BackendExit Read(IBackendProcess process)
    {
        DateTimeOffset? started = process.StartedAt;
        double? uptimeSeconds = started is { } at
            ? Math.Max(0, (DateTimeOffset.UtcNow - at).TotalSeconds)
            : null;
        return new BackendExit(uptimeSeconds, process.ExitCode);
    }
}

internal sealed class BackendProcess(Process process, string executablePath) : IBackendProcess
{
    private readonly Process _process = process;

    public int Id { get; } = process.Id;
    public string ExecutablePath { get; } = Path.GetFullPath(executablePath);

    public DateTimeOffset? StartedAt
    {
        get
        {
            try { return _process.StartTime; }
            catch (Exception ex)
            {
                DeckleAnytypeSource.Log.BackendProcessQueryFailed(
                    Id, "start_time", ExceptionTypeName.Of(ex), ex.Message);
                return null;
            }
        }
    }

    public bool HasExited
    {
        get
        {
            try { return _process.HasExited; }
            catch (Exception ex)
            {
                DeckleAnytypeSource.Log.BackendProcessQueryFailed(
                    Id, "has_exited", ExceptionTypeName.Of(ex), ex.Message);
                return true;
            }
        }
    }

    public int? ExitCode
    {
        get
        {
            try { return _process.ExitCode; }
            catch (Exception ex)
            {
                DeckleAnytypeSource.Log.BackendProcessQueryFailed(
                    Id, "exit_code", ExceptionTypeName.Of(ex), ex.Message);
                return null;
            }
        }
    }

    public Task WaitForExitAsync(CancellationToken ct) => _process.WaitForExitAsync(ct);

    public bool TryTerminate(out string exType, out string exMessage)
    {
        exType = "";
        exMessage = "";
        try
        {
            _process.Kill();
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception
            or InvalidOperationException or NotSupportedException)
        {
            if (HasExited) return true;
            exType = ExceptionTypeName.Of(ex);
            exMessage = ex.Message;
            return false;
        }
    }

    public void Dispose() => _process.Dispose();
}
