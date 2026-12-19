using Deckle.Diagnostics;

namespace Deckle.Anytype;

internal sealed record BackendReconciliationResult(
    BackendStartOutcome Outcome,
    IBackendProcess? Process,
    string ReconciliationId,
    string Decision,
    int PendingProcessId = 0,
    BackendReplacement? Replacement = null,
    int? ExitCode = null);

internal enum BackendReplaceOutcome { Ended, Declined, Refused }

internal sealed record BackendReplacement(
    BackendReplaceOutcome Outcome,
    string ExType = "",
    string ExMessage = "");

internal static class BackendTriggers
{
    internal const string Startup = "startup";
    internal const string ProcessExit = "process-exit";
    internal const string StartFailed = "start-failed";

    internal static bool IsRestart(string trigger) => trigger != Startup;
}

internal interface IBackendReconciler
{
    Task<BackendReconciliationResult> ReconcileAsync(
        string trigger, CancellationToken ct, int replaceProcessId = 0);
}

internal sealed class BackendReconciler : IBackendReconciler
{
    // Anytype's REST listener answers 200 only after its auto-login, about 2.6 s after the serve starts
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ProbeInterval = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan TerminationWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TerminationPoll = TimeSpan.FromMilliseconds(100);

    private readonly IBackendProviderCatalog _provider;
    private readonly IBackendProcessHost _processes;
    private readonly IBackendListenerOwner _listener;
    private readonly IBackendHealthProbe _health;
    private readonly IBackendReconciliationCoordinator _coordinator;
    private readonly IBackendTime _time;

    internal BackendReconciler(
        IBackendProviderCatalog provider,
        IBackendProcessHost processes,
        IBackendListenerOwner listener,
        IBackendHealthProbe health,
        IBackendReconciliationCoordinator coordinator,
        IBackendTime time)
    {
        _provider = provider;
        _processes = processes;
        _listener = listener;
        _health = health;
        _coordinator = coordinator;
        _time = time;
    }

    internal static BackendReconciler CreateDefault(IBackendHealthProbe health) => new(
        BackendInstallation.ProviderCatalog,
        new BackendProcessHost(),
        new BackendListenerOwner(),
        health,
        new BackendReconciliationLease(),
        new BackendTime());

    public async Task<BackendReconciliationResult> ReconcileAsync(
        string trigger,
        CancellationToken ct,
        int replaceProcessId = 0)
    {
        string id = Guid.NewGuid().ToString("N");
        long started = _time.GetTimestamp();
        DeckleAnytypeSource.Log.BackendReconciliationStarted(id, trigger);
        try
        {
            BackendReconciliationResult result = await _coordinator.RunAsync(
                id,
                _ =>
                {
                    BackendReplacement? replacement = replaceProcessId != 0
                        ? ReplaceWedgedServe(id, replaceProcessId, ct)
                        : null;
                    BackendReconciliationResult reconciled = ReconcileProtected(
                        id, BackendTriggers.IsRestart(trigger), ct);
                    return replacement is null ? reconciled : reconciled with { Replacement = replacement };
                },
                ct).ConfigureAwait(false);
            DeckleAnytypeSource.Log.BackendReconciliationCompleted(
                id, result.Decision, result.Process?.Id ?? result.PendingProcessId,
                _time.GetElapsedTime(started).TotalMilliseconds);
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            DeckleAnytypeSource.Log.BackendReconciliationCancelled(
                id, _time.GetElapsedTime(started).TotalMilliseconds);
            DeckleCancellationSource.Log.OperationCancelledDetail(
                CancelledOperations.AnytypeReconcile,
                CancellationReasons.Upstream,
                (int)_time.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            DeckleAnytypeSource.Log.BackendReconciliationFailed(
                id, ExceptionTypeName.Of(ex), ex.Message,
                _time.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }

    private BackendReplacement ReplaceWedgedServe(string id, int processId, CancellationToken ct)
    {
        using IBackendProcess? serve = _processes.Open(processId);
        if (serve is null) return Declined(id, processId, "gone");
        if (serve.HasExited) return Declined(id, processId, "exited");

        bool trusted;
        try
        {
            trusted = IsTrusted(serve.ExecutablePath);
        }
        catch (Exception ex) when (ex is
            ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            trusted = false;
        }
        if (!trusted) return Declined(id, processId, "not_trusted");

        BackendListenerSnapshot listener = _listener.Inspect();
        if (listener.State == BackendListenerState.Owned && listener.ProcessId == processId)
            return Declined(id, processId, "owns_listener");
        if (listener.State is BackendListenerState.Failed or BackendListenerState.Ambiguous)
            return Declined(id, processId, "listener_unreadable");

        if (!serve.TryTerminate(out string exType, out string exMessage))
            return new(BackendReplaceOutcome.Refused, exType, exMessage);

        long waitStarted = _time.GetTimestamp();
        while (!serve.HasExited)
        {
            if (_time.GetElapsedTime(waitStarted) >= TerminationWait)
                return new(
                    BackendReplaceOutcome.Refused, "TimeoutException",
                    $"the process was still running {TerminationWait.TotalSeconds:F0} s after it was ended");
            _time.Delay(TerminationPoll, ct);
        }
        return new(BackendReplaceOutcome.Ended);
    }

    private static BackendReplacement Declined(string id, int processId, string reason)
    {
        DeckleAnytypeSource.Log.BackendWedgedServeEndDeclined(processId, reason, id);
        return new(BackendReplaceOutcome.Declined);
    }

    private BackendReconciliationResult ReconcileProtected(string id, bool inRestart, CancellationToken ct)
    {
        long started = _time.GetTimestamp();
        IBackendProcess? spawned = null;
        bool spawnAttempted = false;
        int pendingId = 0;
        string? inspectionError = null;
        try
        {
            while (_time.GetElapsedTime(started) < ReadinessTimeout)
            {
                ct.ThrowIfCancellationRequested();

                BackendListenerSnapshot first = _listener.Inspect();

                if (first.State == BackendListenerState.Failed)
                {
                    inspectionError = first.Error ?? "listener inspection failed";
                    _time.Delay(ProbeInterval, ct);
                    continue;
                }

                inspectionError = null;
                if (first.State == BackendListenerState.Owned) pendingId = first.ProcessId;
                if (first.State == BackendListenerState.Ambiguous)
                    return Conflict(id, first, "listener_ambiguous", null);

                if (first.State == BackendListenerState.Owned)
                {
                    BackendReconciliationResult? adopted = TryAdoptOwner(id, first, spawned, ct);
                    if (adopted is not null)
                    {
                        if (ReferenceEquals(adopted.Process, spawned))
                        {
                            spawned = null;
                        }
                        else
                        {
                            spawned?.Dispose();
                            spawned = null;
                        }
                        return adopted;
                    }
                }
                else if (spawned is not null && spawned.HasExited)
                {
                    BackendExit exit = inRestart
                        ? BackendProcessReport.AttemptStopped(spawned, id)
                        : BackendProcessReport.Stopped(spawned, id);
                    return Result(BackendStartOutcome.StartRejected, null, id, "start-rejected") with
                    {
                        ExitCode = exit.ExitCode,
                    };
                }

                IReadOnlyList<IBackendProcess> running = _processes.FindRunning(
                    _provider.TrustedExecutablePaths());
                try
                {
                    IBackendProcess? alive = running.FirstOrDefault(process => !process.HasExited);
                    if (alive is not null) pendingId = alive.Id;
                    if (alive is null && spawned is null && !spawnAttempted)
                    {
                        BackendProcessSpec? spec = _provider.ResolveActiveSpec();
                        if (spec is null)
                        {
                            DeckleAnytypeSource.Log.BackendNotProvisioned();
                            return Result(BackendStartOutcome.NotProvisioned, null, id, "not-provisioned");
                        }

                        ct.ThrowIfCancellationRequested();
                        if (inRestart) DeckleAnytypeSource.Log.BackendRestartAttemptStarting(id);
                        else DeckleAnytypeSource.Log.BackendStarting(id);
                        spawned = _processes.Spawn(spec, inRestart);
                        spawnAttempted = true;
                        if (spawned is null)
                            return Result(BackendStartOutcome.StartRejected, null, id, "start-rejected");
                        pendingId = spawned.Id;
                    }
                }
                finally
                {
                    foreach (IBackendProcess process in running) process.Dispose();
                }

                _time.Delay(ProbeInterval, ct);
            }

            if (inRestart) DeckleAnytypeSource.Log.BackendRestartAttemptTimedOut(pendingId, id);
            else DeckleAnytypeSource.Log.BackendStartTimedOut(pendingId, id);
            spawned?.Dispose();
            spawned = null;
            string decision = inspectionError is null
                ? "timed-out"
                : $"listener_query_failed: {inspectionError}";
            return new(BackendStartOutcome.TimedOut, null, id, decision, pendingId);
        }
        finally
        {
            spawned?.Dispose();
        }
    }

    private BackendReconciliationResult? TryAdoptOwner(
        string id,
        BackendListenerSnapshot first,
        IBackendProcess? spawned,
        CancellationToken ct)
    {
        IBackendProcess? owner = spawned is not null && spawned.Id == first.ProcessId
            ? spawned
            : _processes.Open(first.ProcessId);
        if (owner is null) return Conflict(id, first, "owner_unreadable", "owner process is unreadable");

        bool transferOwner = !ReferenceEquals(owner, spawned);
        try
        {
            if (!IsTrusted(owner.ExecutablePath))
                return Conflict(id, first, "owner_untrusted", Path.GetFileName(owner.ExecutablePath));
            if (owner.HasExited) return null;

            bool healthy = _health.ProbeAsync(ct).GetAwaiter().GetResult().Healthy;
            BackendListenerSnapshot second = _listener.Inspect();
            DeckleAnytypeSource.Log.BackendListenerObserved(
                id, first.ProcessId, second.ProcessId, healthy,
                Path.GetFileName(owner.ExecutablePath));

            if (!healthy || second.State != BackendListenerState.Owned ||
                second.ProcessId != first.ProcessId || owner.HasExited)
                return null;

            string mode = ReferenceEquals(owner, spawned) ? "spawned" : "adopted";
            DeckleAnytypeSource.Log.BackendProcessAttached(owner.Id, mode);
            DeckleAnytypeSource.Log.BackendReady(id);
            BackendReconciliationResult result = Result(
                mode == "spawned" ? BackendStartOutcome.Started : BackendStartOutcome.AlreadyRunning,
                owner, id, mode);
            transferOwner = false;
            return result;
        }
        finally
        {
            if (transferOwner) owner.Dispose();
        }
    }

    private BackendReconciliationResult Conflict(
        string id,
        BackendListenerSnapshot snapshot,
        string reason,
        string? detail)
    {
        DeckleAnytypeSource.Log.BackendEndpointConflict(reason, snapshot.ProcessId);
        DeckleAnytypeSource.Log.BackendEndpointConflictDetail(
            id, snapshot.ProcessId, detail ?? snapshot.Error ?? snapshot.State.ToString());
        return Result(BackendStartOutcome.EndpointConflict, null, id, "endpoint-conflict");
    }

    private bool IsTrusted(string executablePath) => _provider.TrustedExecutablePaths()
        .Any(path => string.Equals(
            Path.GetFullPath(path), Path.GetFullPath(executablePath),
            StringComparison.OrdinalIgnoreCase));

    private static BackendReconciliationResult Result(
        BackendStartOutcome outcome,
        IBackendProcess? process,
        string id,
        string decision) => new(outcome, process, id, decision);
}
