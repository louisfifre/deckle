using Deckle.Anytype;
using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "integration")]
public sealed class BackendReconciliationLeaseTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Abandoned_lease_is_acquired_and_reinspected()
    {
        string name = $"Deckle.Anytype.Tests.{Guid.NewGuid():N}";
        var options = new NamedWaitHandleOptions
        {
            CurrentUserOnly = true,
            CurrentSessionOnly = false,
        };
        using var keeper = new Mutex(false, name, options);
        using var owned = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            var abandoned = new Mutex(false, name, options);
            abandoned.WaitOne();
            owned.Set();
        });
        thread.Start();
        owned.Wait(Ct);
        thread.Join();

        bool observedAbandoned = false;
        var lease = new BackendReconciliationLease(name);
        BackendReconciliationResult result = await lease.RunAsync(
            "test",
            abandoned =>
            {
                observedAbandoned = abandoned;
                return new(
                    BackendStartOutcome.NotProvisioned, null,
                    "test", "not-provisioned");
            },
            Ct);

        Assert.True(observedAbandoned);
        Assert.Equal(BackendStartOutcome.NotProvisioned, result.Outcome);
    }

    [Fact]
    public async Task A_lease_wait_cancelled_by_its_token_emits_the_cancellation_detail()
    {
        string name = $"Deckle.Anytype.Tests.{Guid.NewGuid():N}";
        using var listener = new Deckle.TestSupport.TestEventListener("Deckle-Cancellation");
        using var held = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            using var mutex = new Mutex(false, name, new NamedWaitHandleOptions
            {
                CurrentUserOnly = true,
                CurrentSessionOnly = false,
            });
            mutex.WaitOne();
            held.Set();
            release.Wait();
            mutex.ReleaseMutex();
        });
        holder.Start();
        held.Wait(Ct);
        using var cts = new CancellationTokenSource();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var lease = new BackendReconciliationLease(name, () => waiting.TrySetResult());

        Task<BackendReconciliationResult> pending = lease.RunAsync(
            "test",
            _ => new(BackendStartOutcome.NotProvisioned, null, "test", "not-provisioned"),
            cts.Token);
        await waiting.Task.WaitAsync(Ct);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        release.Set();
        holder.Join();
        Assert.Contains(
            listener.Events,
            e => e.EventId == DeckleCancellationSource.EvtOperationCancelledDetail
                && e.Payload?[0] as string == CancelledOperations.AnytypeReconcileLease
                && e.Payload?[1] as string == CancellationReasons.Upstream);
    }
}
