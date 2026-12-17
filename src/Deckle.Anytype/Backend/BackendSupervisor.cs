using System.Diagnostics;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public enum BackendStartOutcome
{
    AlreadyRunning,
    Started,
    NotProvisioned,
    StartRejected,
    TimedOut,
    EndpointConflict,
}

public sealed class BackendSupervisor : IDisposable, IAsyncDisposable
{
    private static readonly TimeSpan[] RestartBackoff =
        [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(60)];
    private static readonly TimeSpan StableUptime = TimeSpan.FromMinutes(5);

    private const int RestartsFailingThreshold = 3;

    internal const int MaxConsecutiveFailures = 8;

    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(30);
    private const int UnresponsiveThreshold = 3;

    internal static readonly TimeSpan WedgedServeGrace = TimeSpan.FromMinutes(5);

    private readonly IBackendReconciler _reconciler;
    private readonly IBackendHealthProbe _health;
    private readonly IBackendTime _time;
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly object _gate = new();
    private Task<BackendStartOutcome>? _initializationTask;
    private Task? _watchTask;
    private Task? _disposalTask;
    private bool _disposed;
    private bool _exhausted;

    public BackendSupervisor(BackendHealthProbe health)
        : this(BackendReconciler.CreateDefault(health), health, new BackendTime())
    {
    }

    internal BackendSupervisor(
        IBackendReconciler reconciler,
        IBackendHealthProbe health,
        IBackendTime time)
    {
        _reconciler = reconciler;
        _health = health;
        _time = time;
    }

    public Task<BackendStartOutcome> EnsureRunningAsync(CancellationToken ct = default)
    {
        Task<BackendStartOutcome> initialization;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            initialization = _initializationTask ??= InitializeAsync(_lifetimeCts.Token);
        }

        return ct.CanBeCanceled ? initialization.WaitAsync(ct) : initialization;
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposalTask is not null)
                return new ValueTask(_disposalTask);

            _disposed = true;
            _lifetimeCts.Cancel();
            _disposalTask = DisposeCoreAsync(_initializationTask);
            return new ValueTask(_disposalTask);
        }
    }

    private async Task DisposeCoreAsync(Task<BackendStartOutcome>? initialization)
    {
        Task? watch;
        try
        {
            await IgnoreCancellation(initialization).ConfigureAwait(false);
            lock (_gate) watch = _watchTask;
            await IgnoreCancellation(watch).ConfigureAwait(false);
        }
        finally
        {
            _health.Dispose();
            _lifetimeCts.Dispose();
        }
    }

    private async Task<BackendStartOutcome> InitializeAsync(CancellationToken lifetimeToken)
    {
        long startedAt = _time.GetTimestamp();
        BackendReconciliationResult result = await _reconciler
            .ReconcileAsync(BackendTriggers.Startup, lifetimeToken)
            .ConfigureAwait(false);
        if (result.Process is not null)
        {
            lock (_gate)
            {
                if (_disposed)
                {
                    result.Process.Dispose();
                    return result.Outcome;
                }
                IBackendProcess process = result.Process;
                _watchTask = SuperviseAsync(ct => WatchAsync(process, 0, ct), _lifetimeCts.Token);
            }
        }
        else if (result.Outcome is BackendStartOutcome.EndpointConflict)
        {
            DeckleAnytypeSource.Log.BackendSupervisionGaveUp("endpoint_conflict", result.ReconciliationId);
            OpenUserIncident("endpoint_conflict");
        }
        else if (result.Outcome is BackendStartOutcome.NotProvisioned)
        {
            DeckleAnytypeSource.Log.BackendSupervisionGaveUp("not_provisioned", result.ReconciliationId);
        }
        else if (result.Outcome is BackendStartOutcome.StartRejected or BackendStartOutcome.TimedOut)
        {
            lock (_gate)
            {
                if (!_disposed)
                {
                    string startId = result.ReconciliationId;
                    int pendingId = result.Outcome is BackendStartOutcome.TimedOut
                        ? result.PendingProcessId : 0;
                    _watchTask = SuperviseAsync(
                        ct => RecoverAsync(startId, pendingId, startedAt, 0, ct), _lifetimeCts.Token);
                }
            }
        }
        return result.Outcome;
    }

    private static async Task SuperviseAsync(Func<CancellationToken, Task> body, CancellationToken ct)
    {
        try
        {
            await body(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            DeckleAnytypeSource.Log.BackendSupervisionStopped();
            DeckleCancellationSource.Log.OperationCancelledDetail(
                CancelledOperations.AnytypeSupervise, CancellationReasons.Shutdown, -1);
        }
        catch (Exception ex)
        {
            DeckleAnytypeSource.Log.BackendSupervisionFailed(ExceptionTypeName.Of(ex), ex.Message);
            throw;
        }
    }

    public bool Resume()
    {
        lock (_gate)
        {
            if (_disposed || !_exhausted) return false;
            _exhausted = false;
            string incidentId = WorkId.Next();
            long since = _time.GetTimestamp();
            _watchTask = SuperviseAsync(
                ct => RecoverAsync(incidentId, 0, since, 0, ct), _lifetimeCts.Token);
            return true;
        }
    }

    private async Task RecoverAsync(
        string incidentId, int pendingProcessId, long unreadySince, int streak, CancellationToken ct)
    {
        (IBackendProcess? process, _, streak) = await RestartAsync(
            BackendTriggers.StartFailed, attempt: 0, streak, incidentId, ct,
            pendingProcessId, unreadySince).ConfigureAwait(false);
        if (process is not null)
            await WatchAsync(process, streak, ct).ConfigureAwait(false);
    }

    private async Task WatchAsync(IBackendProcess process, int streak, CancellationToken ct)
    {
        IBackendProcess? current = process;
        int attempt = 0;
        try
        {
            while (current is not null)
            {
                await WaitForExitAsync(current, ct).ConfigureAwait(false);
                string incidentId = WorkId.Next();
                BackendExit exit = BackendProcessReport.Stopped(current, incidentId);
                current.Dispose();
                current = null;

                bool stable = exit.UptimeSeconds >= StableUptime.TotalSeconds;
                attempt = stable ? 0 : attempt;
                streak = stable ? 0 : streak + 1;
                if (streak >= MaxConsecutiveFailures)
                {
                    Exhaust(streak, "process-exit", exit.ExitCode, "", "", incidentId);
                    return;
                }
                (current, attempt, streak) = await RestartAsync(
                    BackendTriggers.ProcessExit, attempt, streak, incidentId, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            current?.Dispose();
        }
    }

    private async Task<(IBackendProcess? Process, int Attempt, int Streak)> RestartAsync(
        string trigger, int attempt, int streak, string incidentId, CancellationToken ct,
        int pendingProcessId = 0, long unreadySince = 0)
    {
        long downSince = _time.GetTimestamp();
        int failures = 0;
        int unreadyPid = pendingProcessId;
        var asked = new HashSet<int>();
        while (true)
        {
            TimeSpan delay = RestartBackoff[Math.Min(attempt, RestartBackoff.Length - 1)];
            DeckleAnytypeSource.Log.BackendRestartScheduled(attempt + 1, delay.TotalMilliseconds);
            await Task.Run(() => _time.Delay(delay, ct), ct).ConfigureAwait(false);

            int replacePid = 0;
            double unreadySeconds = 0;
            if (unreadyPid != 0 && !asked.Contains(unreadyPid))
            {
                TimeSpan unready = _time.GetElapsedTime(unreadySince);
                if (unready >= WedgedServeGrace)
                {
                    replacePid = unreadyPid;
                    unreadySeconds = unready.TotalSeconds;
                    asked.Add(replacePid);
                }
            }

            long attemptStarted = _time.GetTimestamp();
            BackendReconciliationResult? result = null;
            string outcome;
            string exType = "";
            string exMessage = "";
            try
            {
                result = await _reconciler
                    .ReconcileAsync(trigger, ct, replacePid)
                    .ConfigureAwait(false);
                outcome = result.Decision;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                outcome = "exception";
                exType = ExceptionTypeName.Of(ex);
                exMessage = ex.Message;
            }
            attempt = Math.Min(attempt + 1, RestartBackoff.Length - 1);

            switch (result?.Replacement)
            {
                case { Outcome: BackendReplaceOutcome.Ended }:
                    DeckleAnytypeSource.Log.BackendWedgedServeEnded(replacePid, unreadySeconds, incidentId);
                    break;
                case { Outcome: BackendReplaceOutcome.Refused } refused:
                    DeckleAnytypeSource.Log.BackendWedgedServeEndRefused(
                        replacePid, refused.ExType, refused.ExMessage, incidentId);
                    break;
            }

            if (result is not null)
            {
                int pending = result.Outcome is BackendStartOutcome.TimedOut ? result.PendingProcessId : 0;
                if (pending != unreadyPid)
                    unreadySince = attemptStarted;
                unreadyPid = pending;
            }

            if (result?.Process is not null)
            {
                DeckleAnytypeSource.Log.BackendRecovered(
                    failures + 1, _time.GetElapsedTime(downSince).TotalSeconds, incidentId);
                CloseUserIncident();
                return (result.Process, attempt, streak);
            }
            if (result?.Outcome is BackendStartOutcome.NotProvisioned)
            {
                DeckleAnytypeSource.Log.BackendSupervisionGaveUp("not_provisioned", incidentId);
                OpenUserIncident("not_provisioned");
                return (null, attempt, streak);
            }
            if (result?.Outcome is BackendStartOutcome.EndpointConflict)
            {
                DeckleAnytypeSource.Log.BackendSupervisionGaveUp("endpoint_conflict", incidentId);
                OpenUserIncident("endpoint_conflict");
                return (null, attempt, streak);
            }

            failures++;
            bool awaitsReplacement = result is { Outcome: BackendStartOutcome.TimedOut, PendingProcessId: not 0 }
                && !asked.Contains(result.PendingProcessId);
            if (!awaitsReplacement) streak++;
            DeckleAnytypeSource.Log.BackendRestartAttemptFailed(failures, outcome, exType, exMessage, incidentId);
            if (failures == RestartsFailingThreshold)
            {
                DeckleAnytypeSource.Log.BackendRestartsFailing(failures, outcome, exType, exMessage, incidentId);
                OpenUserIncident("restarts_failing");
            }
            if (streak >= MaxConsecutiveFailures)
            {
                Exhaust(streak, outcome, result?.ExitCode, exType, exMessage, incidentId);
                return (null, attempt, streak);
            }
        }
    }

    private void Exhaust(
        int streak, string lastOutcome, int? exitCode, string exType, string exMessage, string incidentId)
    {
        DeckleAnytypeSource.Log.BackendRestartsExhausted(
            streak, lastOutcome, exitCode ?? 0, exitCode.HasValue, exType, exMessage, incidentId);
        lock (_gate) _exhausted = true;
        UserIncidentRegistry.Instance.Close(UserIncidents.AnytypeBackend);
        OpenUserIncident("restarts_exhausted");
    }

    private async Task WaitForExitAsync(IBackendProcess process, CancellationToken ct)
    {
        using var exited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        Task monitor = MonitorHealthAsync(exited.Token);
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            exited.Cancel();
            await monitor.ConfigureAwait(false);
        }
    }

    private async Task MonitorHealthAsync(CancellationToken ct)
    {
        int failures = 0;
        long failingSince = 0;
        using IDisposable armed = HotLoops.AnytypeHealthProbe.Arm();
        try
        {
            while (true)
            {
                await Task.Delay(HealthInterval, ct).ConfigureAwait(false);
                BackendHealth health;
                try
                {
                    health = await _health.ProbeAsync(ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    DeckleAnytypeSource.Log.BackendHealthProbeFailed(ExceptionTypeName.Of(ex), ex.Message);
                    health = new BackendHealth(false, "exception");
                }

                if (health.Healthy)
                {
                    if (failures >= UnresponsiveThreshold)
                    {
                        DeckleAnytypeSource.Log.BackendResponsive(
                            failures, Stopwatch.GetElapsedTime(failingSince).TotalSeconds);
                        CloseUserIncident();
                    }
                    failures = 0;
                    continue;
                }

                if (failures++ == 0) failingSince = Stopwatch.GetTimestamp();
                if (failures == UnresponsiveThreshold)
                {
                    DeckleAnytypeSource.Log.BackendUnresponsive(failures, health.Reason);
                    OpenUserIncident("unresponsive");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private static void OpenUserIncident(string reason)
        => UserIncidentRegistry.Instance.Open(UserIncidents.AnytypeBackend, reason);

    private static void CloseUserIncident()
        => UserIncidentRegistry.Instance.Close(UserIncidents.AnytypeBackend);

    private static async Task IgnoreCancellation(Task? task)
    {
        if (task is null) return;
        try { await task.ConfigureAwait(false); }
        catch (OperationCanceledException) { }
    }
}
