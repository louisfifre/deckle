using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace Deckle.Diagnostics;

public sealed class LogWindowSink : ILogSink
{
    private const int BufferCapacity = 5000;

    private readonly EventEntry?[] _buffer = new EventEntry?[BufferCapacity];
    private readonly object _lock = new();
    private ILogWindowSink[] _sinkSnapshot = Array.Empty<ILogWindowSink>();
    private int _bufferStart;
    private int _bufferCount;

    public bool Wants(EventEntry entry)
        => entry.Kind == ObservationKind.Operational;

    public void Write(EventEntry entry)
    {
        ILogWindowSink[] snapshot;
        lock (_lock)
        {
            int writeIndex = (_bufferStart + _bufferCount) % BufferCapacity;
            _buffer[writeIndex] = entry;

            if (_bufferCount < BufferCapacity)
            {
                _bufferCount++;
            }
            else
            {
                _bufferStart = (_bufferStart + 1) % BufferCapacity;
            }

            snapshot = Volatile.Read(ref _sinkSnapshot);
        }

        Exception? firstFailure = null;
        foreach (var sink in snapshot)
        {
            try { sink.Write(entry); }
            catch (Exception ex) { firstFailure ??= ex; }
        }

        if (firstFailure is not null)
            ExceptionDispatchInfo.Capture(firstFailure).Throw();
    }

    public void AttachSink(ILogWindowSink sink)
    {
        if (sink is null) throw new ArgumentNullException(nameof(sink));

        Exception? replayFailure = null;
        lock (_lock)
        {
            for (int i = 0; i < _bufferCount; i++)
            {
                EventEntry entry = _buffer[(_bufferStart + i) % BufferCapacity]!;
                try { sink.Write(entry); }
                catch (Exception ex) { replayFailure ??= ex; }
            }

            ILogWindowSink[] current = Volatile.Read(ref _sinkSnapshot);
            var next = new ILogWindowSink[current.Length + 1];
            Array.Copy(current, next, current.Length);
            next[^1] = sink;
            Volatile.Write(ref _sinkSnapshot, next);
        }

        if (replayFailure is not null)
        {
            DeckleDiagnosticsSource.Log.SinkFaulted(
                nameof(LogWindowSink), ExceptionTypeName.Of(replayFailure), replayFailure.Message);
        }
    }

    public void DetachSink(ILogWindowSink sink)
    {
        lock (_lock)
        {
            ILogWindowSink[] current = Volatile.Read(ref _sinkSnapshot);
            int index = Array.IndexOf(current, sink);
            if (index < 0) return;

            if (current.Length == 1)
            {
                Volatile.Write(ref _sinkSnapshot, Array.Empty<ILogWindowSink>());
                return;
            }

            var next = new ILogWindowSink[current.Length - 1];
            if (index > 0) Array.Copy(current, 0, next, 0, index);
            if (index < current.Length - 1)
                Array.Copy(current, index + 1, next, index, current.Length - index - 1);
            Volatile.Write(ref _sinkSnapshot, next);
        }
    }

    public void ClearBuffer()
    {
        lock (_lock)
        {
            Array.Clear(_buffer);
            _bufferStart = 0;
            _bufferCount = 0;
        }
    }
}
