using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.Tracing;
using System.Threading;

namespace Deckle.Diagnostics;

public sealed class DispatchEventListener : EventListener
{
    public const int BootBufferCapacity = 2048;

    private readonly List<SinkSlot> _slots = new();
    private readonly object _sinksLock = new();
    private SinkSlot[] _snapshot = Array.Empty<SinkSlot>();

    private List<EventEntry>? _bootBuffer = new(256);
    private int _bootDropped;

    private int _reportsPending;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _brokenTemplates = new();

    [ThreadStatic]
    private static int _dispatchDepth;

    private static readonly IReadOnlyDictionary<string, object?> EmptyPayload =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());

    private readonly List<EventSource> _earlySources = new();
    private bool _ready;

    public DispatchEventListener()
    {
        EventSource[] early;
        lock (_earlySources)
        {
            _ready = true;
            early = _earlySources.ToArray();
            _earlySources.Clear();
        }
        // EnableEvents takes the runtime's listener lock, which OnEventSourceCreated already holds when it asks for _earlySources
        foreach (var src in early)
            EnableEvents(src, EventLevel.LogAlways, EventKeywords.All);
    }

    public void AddSink(ILogSink sink, bool replayBoot = false)
    {
        if (sink is null) throw new ArgumentNullException(nameof(sink));
        var slot = new SinkSlot(sink);
        bool reportDue = false;
        SinkSlot[] snapshot;
        lock (_sinksLock)
        {
            if (replayBoot && _bootBuffer is not null)
            {
                foreach (EventEntry entry in _bootBuffer)
                    reportDue |= Offer(slot, entry);
            }
            _slots.Add(slot);
            snapshot = _slots.ToArray();
            Volatile.Write(ref _snapshot, snapshot);
        }

        if (!reportDue) return;
        if (_dispatchDepth > 0) Volatile.Write(ref _reportsPending, 1);
        else ReportIncidents(snapshot);
    }

    public void RemoveSink(ILogSink sink)
    {
        lock (_sinksLock)
        {
            int index = _slots.FindIndex(s => ReferenceEquals(s.Sink, sink));
            if (index < 0) return;
            _slots.RemoveAt(index);
            Volatile.Write(ref _snapshot, _slots.ToArray());
        }
    }

    public void CompleteBoot()
    {
        int dropped;
        lock (_sinksLock)
        {
            if (_bootBuffer is null) return;
            _bootBuffer = null;
            dropped = _bootDropped;
        }
        if (dropped > 0)
            DeckleDiagnosticsSource.Log.BootReplayOverflow(dropped, BootBufferCapacity);
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name is null) return;
        if (!eventSource.Name.StartsWith("Deckle-", StringComparison.Ordinal)) return;

        lock (_earlySources)
        {
            if (!_ready)
            {
                _earlySources.Add(eventSource);
                return;
            }
        }
        EnableEvents(eventSource, EventLevel.LogAlways, EventKeywords.All);
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventSource.Name is null) return;

        SinkSlot[] snapshot = Volatile.Read(ref _snapshot);
        bool booting = Volatile.Read(ref _bootBuffer) is not null;
        if (snapshot.Length == 0 && !booting) return;

        var entry = BuildEntry(eventData, out Exception? templateError);

        if (booting)
        {
            lock (_sinksLock)
            {
                if (_bootBuffer is not null)
                {
                    if (_bootBuffer.Count < BootBufferCapacity) _bootBuffer.Add(entry);
                    else _bootDropped++;
                }
                snapshot = _snapshot;
            }
        }

        Dispatch(entry, snapshot);

        if (templateError is not null) ReportBrokenTemplate(entry, templateError);
    }

    private void ReportBrokenTemplate(EventEntry entry, Exception error)
    {
        if (!_brokenTemplates.TryAdd($"{entry.Provider}/{entry.EventName}", 0)) return;

        DeckleDiagnosticsSource.Log.MessageTemplateBroken(
            entry.Provider, entry.EventName, ExceptionTypeName.Of(error));
    }

    private void Dispatch(EventEntry entry, SinkSlot[] snapshot)
    {
        _dispatchDepth++;
        try
        {
            bool stateChanged = false;
            foreach (SinkSlot slot in snapshot)
                stateChanged |= Offer(slot, entry);

            if (_dispatchDepth > 1)
            {
                if (stateChanged) Volatile.Write(ref _reportsPending, 1);
                return;
            }

            if (stateChanged || Volatile.Read(ref _reportsPending) != 0)
                ReportIncidents(snapshot);
        }
        finally
        {
            _dispatchDepth--;
        }
    }

    private static bool Offer(SinkSlot slot, EventEntry entry)
    {
        try
        {
            if (!slot.Sink.Wants(entry)) return false;
            slot.Sink.Write(entry);
        }
        catch (Exception ex)
        {
            lock (slot)
            {
                slot.Failures++;
                if (slot.Faulted) return false;
                slot.Faulted = true;
                slot.FaultError = ex;
                slot.FaultReported = false;
                return true;
            }
        }

        if (!Volatile.Read(ref slot.Faulted)) return false;
        lock (slot)
        {
            if (!slot.Faulted) return false;
            slot.Faulted = false;
            slot.RecoveredAfter = slot.Failures;
            slot.Failures = 0;
            slot.RecoveryPending = true;
            return true;
        }
    }

    private void ReportIncidents(SinkSlot[] snapshot)
    {
        Volatile.Write(ref _reportsPending, 0);
        foreach (SinkSlot slot in snapshot)
        {
            string? faultType = null, faultMessage = null;
            int recoveredAfter = -1;
            lock (slot)
            {
                if (slot.Faulted && !slot.FaultReported)
                {
                    slot.FaultReported = true;
                    faultType = ExceptionTypeName.Of(slot.FaultError, "(unknown)");
                    faultMessage = slot.FaultError?.Message ?? string.Empty;
                }
                if (slot.RecoveryPending)
                {
                    slot.RecoveryPending = false;
                    recoveredAfter = slot.RecoveredAfter;
                }
            }
            if (faultType is not null)
                DeckleDiagnosticsSource.Log.SinkFaulted(slot.Name, faultType, faultMessage!);
            if (recoveredAfter >= 0)
                DeckleDiagnosticsSource.Log.SinkRecovered(slot.Name, recoveredAfter);
        }
    }

    private static object? RedactPaths(object? value)
        => value is string text ? PathRedaction.Redact(text) : value;

    private static EventEntry BuildEntry(EventWrittenEventArgs e, out Exception? templateError)
    {
        templateError = null;
        var names = e.PayloadNames;
        var values = e.Payload;
        int count = names is null ? 0 : names.Count;
        IReadOnlyDictionary<string, object?> payload = EmptyPayload;
        if (count > 0)
        {
            var dict = new Dictionary<string, object?>(count, StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string key = names![i];
                object? value = (values is not null && i < values.Count) ? RedactPaths(values[i]) : null;
                dict[key] = value;
            }
            payload = dict;
        }

        string? formatted = null;
        if (!string.IsNullOrEmpty(e.Message) && values is not null)
        {
            try
            {
                var arr = new object?[values.Count];
                for (int i = 0; i < values.Count; i++) arr[i] = RedactPaths(values[i]);
                formatted = string.Format(System.Globalization.CultureInfo.InvariantCulture, e.Message, arr);
            }
            catch (Exception ex)
            {
                templateError = ex;
            }
        }

        return new EventEntry(
            timestamp: DateTimeOffset.Now,
            provider: e.EventSource.Name!,
            eventName: e.EventName ?? "(unnamed)",
            level: e.Level,
            keywords: e.Keywords,
            kind: ObservationTags.GetKind(e.Tags),
            formattedMessage: formatted,
            payload: payload,
            milestone: ObservationTags.IsMilestone(e.Tags),
            summary: ObservationTags.IsSummary(e.Tags),
            messageShowsValues: HasPlaceholder(e.Message));
    }

    private static bool HasPlaceholder(string? template)
    {
        if (string.IsNullOrEmpty(template)) return false;
        for (int i = template.IndexOf('{'); i >= 0 && i < template.Length - 1; i = template.IndexOf('{', i + 1))
        {
            if (char.IsAsciiDigit(template[i + 1])) return true;
        }
        return false;
    }

    public IReadOnlyList<SinkFlushFailure> FlushSinks() => FlushSinks(Timeout.InfiniteTimeSpan);

    public IReadOnlyList<SinkFlushFailure> FlushSinks(TimeSpan timeout)
    {
        var failures = new List<SinkFlushFailure>();
        SinkSlot[] snapshot = Volatile.Read(ref _snapshot);
        foreach (SinkSlot slot in snapshot)
        {
            if (slot.Sink is not IFlushableLogSink flushable) continue;
            try
            {
                if (!flushable.TryFlush(timeout))
                    failures.Add(new SinkFlushFailure(slot.Name, null));
            }
            catch (Exception ex)
            {
                failures.Add(new SinkFlushFailure(slot.Name, ex));
            }
        }

        foreach (SinkFlushFailure failure in failures)
        {
            if (failure.Error is null)
                DeckleDiagnosticsSource.Log.FlushTimedOut(failure.Sink, (int)timeout.TotalMilliseconds);
            else
                DeckleDiagnosticsSource.Log.FlushFailed(
                    failure.Sink, ExceptionTypeName.Of(failure.Error), failure.Error.Message);
        }
        return failures;
    }

    private sealed class SinkSlot
    {
        public SinkSlot(ILogSink sink)
        {
            Sink = sink;
            Name = sink.GetType().Name;
        }

        public ILogSink Sink { get; }
        public string Name { get; }

        public bool Faulted;
        public bool FaultReported;
        public Exception? FaultError;
        public int Failures;
        public bool RecoveryPending;
        public int RecoveredAfter;
    }
}

public sealed record SinkFlushFailure(string Sink, Exception? Error);
