using Deckle.Anytype;
using Deckle.Diagnostics;

namespace Deckle.App;

public partial class App
{
    private CancellationTokenSource? _anytypeLifetimeCts;
    private Task? _anytypeRuntimeTask;

    private void StartAnytypeRuntime()
    {
        var cts = new CancellationTokenSource();
        _anytypeLifetimeCts = cts;
        _anytypeRuntimeTask = RunAnytypeRuntimeAsync(cts.Token);
    }

    private async Task RunAnytypeRuntimeAsync(CancellationToken ct)
    {
        BackendSupervisor? supervisor = null;
        GatewaySupervisor? gateway = null;
        DeletionApprovalPipeServer? approvals = null;

        string endOutcome = "cancelled";
        string endReason = "shutdown";
        string endExType = "";
        string endExMessage = "";

        string phase = "prepare";

        try
        {
            phase = "prepare";
            await BackendInstallation.PrepareAsync(ct).ConfigureAwait(false);

            phase = "supervise";
            supervisor = new BackendSupervisor(new BackendHealthProbe());
            BackendStartOutcome outcome = await supervisor
                .EnsureRunningAsync(ct)
                .ConfigureAwait(false);
            if (outcome == BackendStartOutcome.EndpointConflict)
            {
                (endOutcome, endReason) = ("failed", "endpoint_conflict");
                return;
            }
            if (outcome == BackendStartOutcome.NotProvisioned)
            {
                (endOutcome, endReason) = ("skipped", "not_provisioned");
                return;
            }
            ct.ThrowIfCancellationRequested();

            phase = "approvals";
            approvals = new DeletionApprovalPipeServer(
                GatewayContract.DeletionApprovalPipeName, DeletionApproval.Current);
            approvals.Start();

            phase = "gateway";
            gateway = new GatewaySupervisor(
                Path.Combine(AppContext.BaseDirectory, GatewayContract.PayloadFolderName));
            gateway.Start();

            await Task.Delay(Timeout.InfiniteTimeSpan, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            DeckleAnytypeSource.Log.AnytypeRuntimeFaulted(phase, ExceptionTypeName.Of(ex), ex.Message);
            (endOutcome, endReason) = ("failed", "exception");
            (endExType, endExMessage) = (ExceptionTypeName.Of(ex), ex.Message);
        }
        finally
        {
            if (gateway is not null)
            {
                try { await gateway.DisposeAsync().ConfigureAwait(false); }
                catch (Exception ex)
                {
                    DeckleAppSource.Log.CleanupFailed("anytype_gateway_supervisor", ExceptionTypeName.Of(ex), ex.Message);
                }
            }

            if (supervisor is not null)
            {
                try { await supervisor.DisposeAsync().ConfigureAwait(false); }
                catch (Exception ex)
                {
                    DeckleAppSource.Log.CleanupFailed("anytype_supervisor", ExceptionTypeName.Of(ex), ex.Message);
                    if (endReason == "shutdown")
                    {
                        (endOutcome, endReason) = ("failed", "supervisor_faulted");
                        (endExType, endExMessage) = (ExceptionTypeName.Of(ex), ex.Message);
                    }
                }
            }

            if (approvals is not null)
            {
                try { await approvals.DisposeAsync().ConfigureAwait(false); }
                catch (Exception ex)
                {
                    DeckleAppSource.Log.CleanupFailed("anytype_delete_approvals", ExceptionTypeName.Of(ex), ex.Message);
                }
            }

            if (endOutcome == "failed")
            {
                if (endReason != "exception")
                    DeckleAppSource.Log.AnytypeRuntimeFailed(endReason, endExType, endExMessage);
            }
            else
                DeckleAppSource.Log.AnytypeRuntimeEnded(endOutcome, endReason, endExType, endExMessage);
        }
    }

    private void ShutdownAnytypeMcp()
    {
        CancellationTokenSource? cts = _anytypeLifetimeCts;
        Task? runtime = _anytypeRuntimeTask;
        _anytypeLifetimeCts = null;
        _anytypeRuntimeTask = null;

        try { cts?.Cancel(); }
        catch (Exception ex)
        {
            DeckleAppSource.Log.CleanupFailed("anytype_cancel", ExceptionTypeName.Of(ex), ex.Message);
        }
        try { runtime?.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
        finally { cts?.Dispose(); }
    }
}
