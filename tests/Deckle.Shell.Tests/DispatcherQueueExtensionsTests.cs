using System;
using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Diagnostics;
using Deckle.Shell;
using Microsoft.UI.Dispatching;
using Xunit;

namespace Deckle.Shell.Tests;

[Collection(ShellObservabilityCollection.Name)]
public class DispatcherQueueExtensionsTests : IDisposable
{
    public DispatcherQueueExtensionsTests()
        => OperationalLogAdmission.Configure(
            static activity => activity == OperationalLogActivity.Windowing);

    public void Dispose()
        => OperationalLogAdmission.Configure(static _ => false);

    [Fact]
    [Trait("Category", "observability")]
    [Trait("Category", "regression")]
    public async Task TryEnqueueObservedDoesNotRecurseSynchronouslyOnReentrantListener()
    {
        var controller = DispatcherQueueController.CreateOnDedicatedThread();
        var queue = controller.DispatcherQueue;
        try
        {
            using var listener = new ReentrantThreadingListener(queue, maxReentry: 50);

            bool ok = queue.TryEnqueueObserved(
                operation: "test",
                caller: "test-caller",
                callback: () => { },
                rejectSource: "TEST",
                rejectWhat: "test enqueue");

            Assert.True(ok);

            Assert.Equal(1, listener.MarshalQueuedCount);
            Assert.False(listener.HitMaxReentry);
        }
        finally
        {
            await controller.ShutdownQueueAsync();
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public async Task TryEnqueueObservedHonorsPriorityParameter()
    {
        var controller = DispatcherQueueController.CreateOnDedicatedThread();
        var queue = controller.DispatcherQueue;
        try
        {
            var order = new ConcurrentQueue<string>();
            var allDone = new CountdownEvent(4);
            using var gate = new ManualResetEventSlim(false);
            var testCt = TestContext.Current.CancellationToken;

            queue.TryEnqueue(() => gate.Wait(TimeSpan.FromSeconds(5), testCt));

            queue.TryEnqueueObserved(
                operation: "priority-test", caller: "test-low-1",
                callback: () => { order.Enqueue("low-1"); allDone.Signal(); },
                rejectSource: "TEST", rejectWhat: "low 1",
                priority: DispatcherQueuePriority.Low);

            queue.TryEnqueueObserved(
                operation: "priority-test", caller: "test-low-2",
                callback: () => { order.Enqueue("low-2"); allDone.Signal(); },
                rejectSource: "TEST", rejectWhat: "low 2",
                priority: DispatcherQueuePriority.Low);

            queue.TryEnqueueObserved(
                operation: "priority-test", caller: "test-normal",
                callback: () => { order.Enqueue("normal"); allDone.Signal(); },
                rejectSource: "TEST", rejectWhat: "normal");

            queue.TryEnqueueObserved(
                operation: "priority-test", caller: "test-high",
                callback: () => { order.Enqueue("high"); allDone.Signal(); },
                rejectSource: "TEST", rejectWhat: "high",
                priority: DispatcherQueuePriority.High);

            gate.Set();
            Assert.True(allDone.Wait(TimeSpan.FromSeconds(5), testCt));

            Assert.Equal(
                new[] { "high", "normal", "low-1", "low-2" },
                order.ToArray());
        }
        finally
        {
            await controller.ShutdownQueueAsync();
        }
    }

    [Fact]
    [Trait("Category", "integration")]
    public async Task TryEnqueueOrLogHonorsPriorityParameter()
    {
        var controller = DispatcherQueueController.CreateOnDedicatedThread();
        var queue = controller.DispatcherQueue;
        try
        {
            var order = new ConcurrentQueue<string>();
            var allDone = new CountdownEvent(3);
            using var gate = new ManualResetEventSlim(false);
            var testCt = TestContext.Current.CancellationToken;

            queue.TryEnqueue(() => gate.Wait(TimeSpan.FromSeconds(5), testCt));

            queue.TryEnqueueOrLog(
                () => { order.Enqueue("low"); allDone.Signal(); },
                "TEST", "low", DispatcherQueuePriority.Low);
            queue.TryEnqueueOrLog(
                () => { order.Enqueue("normal"); allDone.Signal(); },
                "TEST", "normal");
            queue.TryEnqueueOrLog(
                () => { order.Enqueue("high"); allDone.Signal(); },
                "TEST", "high", DispatcherQueuePriority.High);

            gate.Set();
            Assert.True(allDone.Wait(TimeSpan.FromSeconds(5), testCt));

            Assert.Equal(
                new[] { "high", "normal", "low" },
                order.ToArray());
        }
        finally
        {
            await controller.ShutdownQueueAsync();
        }
    }

    private sealed class ReentrantThreadingListener : EventListener
    {
        private const string ProviderName = "Deckle-Threading";

        private readonly DispatcherQueue _queue;
        private readonly int _maxReentry;
        private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;
        private int _reentryCount;
        public int MarshalQueuedCount;
        public bool HitMaxReentry;

        public ReentrantThreadingListener(DispatcherQueue queue, int maxReentry)
        {
            _queue = queue;
            _maxReentry = maxReentry;

            foreach (var source in EventSource.GetSources())
            {
                if (source.Name == ProviderName)
                    EnableEvents(source, EventLevel.LogAlways, EventKeywords.All);
            }
        }

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == ProviderName)
                EnableEvents(eventSource, EventLevel.LogAlways, EventKeywords.All);
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventSource.Name != ProviderName) return;
            if (e.EventId != DeckleThreadingSource.EvtMarshalQueued) return;
            if (Environment.CurrentManagedThreadId != _ownerThreadId) return;

            Interlocked.Increment(ref MarshalQueuedCount);

            int n = Interlocked.Increment(ref _reentryCount);
            if (n > _maxReentry)
            {
                HitMaxReentry = true;
                return;
            }

            _queue.TryEnqueueObserved(
                operation: "reentrant",
                caller: "reentrant-listener",
                callback: () => { },
                rejectSource: "TEST",
                rejectWhat: "reentrant enqueue");
        }
    }
}
