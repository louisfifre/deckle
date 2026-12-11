using System.Runtime.ExceptionServices;
using System.Threading.Channels;

namespace Deckle.Diagnostics;

internal sealed class BoundedWriteQueue<T> : IDisposable where T : class
{
    private readonly Channel<WorkItem> _items;
    private readonly Func<T, ValueTask> _write;
    private readonly Func<ValueTask> _flush;
    private readonly Action _close;
    private readonly Action<Exception>? _onFault;
    private readonly Action<int>? _onRecovered;
    private readonly Action<int>? _onDropped;
    private readonly bool _dropWhenFull;
    private readonly Task _worker;
    private readonly object _lifetimeLock = new();

    private Exception? _lastError;
    private bool _accepting = true;
    private bool _disposed;

    private int _consecutiveFailures;

    private int _dropped;

    public BoundedWriteQueue(
        int capacity,
        Func<T, ValueTask> write,
        Func<ValueTask> flush,
        Action close,
        Action<Exception>? onFault = null,
        Action<int>? onRecovered = null,
        bool dropWhenFull = false,
        Action<int>? onDropped = null)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));

        _items = Channel.CreateBounded<WorkItem>(new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
            AllowSynchronousContinuations = false,
        });
        _write = write ?? throw new ArgumentNullException(nameof(write));
        _flush = flush ?? throw new ArgumentNullException(nameof(flush));
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _onFault = onFault;
        _onRecovered = onRecovered;
        _dropWhenFull = dropWhenFull;
        _onDropped = onDropped;
        _worker = Task.Run(ConsumeAsync);
    }

    public void Enqueue(T value)
    {
        ArgumentNullException.ThrowIfNull(value);

        lock (_lifetimeLock)
        {
            if (!_accepting) return;
            if (_dropWhenFull)
            {
                if (!_items.Writer.TryWrite(WorkItem.ForValue(value)))
                    Interlocked.Increment(ref _dropped);
                return;
            }

            _items.Writer.WriteAsync(WorkItem.ForValue(value))
                .AsTask().GetAwaiter().GetResult();
        }
    }

    public void Flush()
    {
        TryFlush(Timeout.InfiniteTimeSpan);
    }

    public bool TryFlush(TimeSpan timeout)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var completed = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        bool markerQueued;

        if (!Monitor.TryEnter(_lifetimeLock, timeout))
            return false;
        try
        {
            markerQueued = _accepting;
            if (markerQueued)
            {
                ValueTask enqueue = _items.Writer.WriteAsync(WorkItem.ForFlush(completed));
                if (!enqueue.IsCompleted
                    && !enqueue.AsTask().Wait(Remaining(timeout, clock)))
                {
                    return false;
                }
            }
        }
        finally
        {
            Monitor.Exit(_lifetimeLock);
        }

        bool drained = markerQueued
            ? completed.Task.Wait(Remaining(timeout, clock))
            : _worker.Wait(Remaining(timeout, clock));

        ThrowLastError();
        return drained;
    }

    private static TimeSpan Remaining(TimeSpan timeout, System.Diagnostics.Stopwatch clock)
    {
        if (timeout == Timeout.InfiniteTimeSpan) return timeout;
        TimeSpan left = timeout - clock.Elapsed;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    public void Dispose()
    {
        lock (_lifetimeLock)
        {
            if (!_disposed)
            {
                _disposed = true;
                _accepting = false;
                _items.Writer.TryComplete();
            }
        }

        _worker.GetAwaiter().GetResult();
        ThrowLastError();
    }

    private async Task ConsumeAsync()
    {
        try
        {
            await foreach (WorkItem item in _items.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                if (item.FlushCompleted is not null)
                {
                    await TryRunAsync(_flush).ConfigureAwait(false);
                    item.FlushCompleted.TrySetResult(true);
                    continue;
                }

                await WriteTrackedAsync(item.Value!).ConfigureAwait(false);
            }

            await TryRunAsync(_flush).ConfigureAwait(false);
        }
        finally
        {
            try { _close(); }
            catch (Exception ex) { Interlocked.Exchange(ref _lastError, ex); }
        }
    }

    private async ValueTask WriteTrackedAsync(T value)
    {
        try
        {
            await _write(value).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _lastError, ex);
            if (_consecutiveFailures++ == 0 && _onFault is not null)
            {
                Action<Exception> onFault = _onFault;
                _ = Task.Run(() => onFault(ex));
            }
            return;
        }

        ReportDropped();

        if (_consecutiveFailures > 0)
        {
            int failures = _consecutiveFailures;
            _consecutiveFailures = 0;
            Interlocked.Exchange(ref _lastError, null);
            if (_onRecovered is not null)
            {
                Action<int> onRecovered = _onRecovered;
                _ = Task.Run(() => onRecovered(failures));
            }
        }
    }

    private void ReportDropped()
    {
        if (_onDropped is null) return;
        int lost = Interlocked.Exchange(ref _dropped, 0);
        if (lost == 0) return;
        Action<int> onDropped = _onDropped;
        _ = Task.Run(() => onDropped(lost));
    }

    private async ValueTask TryRunAsync(Func<ValueTask> action)
    {
        try { await action().ConfigureAwait(false); }
        catch (Exception ex) { Interlocked.Exchange(ref _lastError, ex); }
    }

    private void ThrowLastError()
    {
        Exception? error = Volatile.Read(ref _lastError);
        if (error is not null)
            ExceptionDispatchInfo.Capture(error).Throw();
    }

    private sealed record WorkItem(T? Value, TaskCompletionSource<bool>? FlushCompleted)
    {
        public static WorkItem ForValue(T value) => new(value, null);
        public static WorkItem ForFlush(TaskCompletionSource<bool> completed) => new(null, completed);
    }
}
