using System.Diagnostics.Tracing;

namespace Deckle.TestSupport;

public sealed class TestEventListener : EventListener
{
    private readonly string _providerName;
    private readonly List<EventWrittenEventArgs> _events = new();
    private readonly object _gate = new();

    public TestEventListener(string providerName)
    {
        _providerName = providerName;

        foreach (var source in EventSource.GetSources())
        {
            if (source.Name == providerName)
            {
                EnableEvents(source, EventLevel.LogAlways, EventKeywords.All);
            }
        }
    }

    public IReadOnlyList<EventWrittenEventArgs> Events
    {
        get
        {
            lock (_gate)
            {
                return _events.ToArray();
            }
        }
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (_providerName is not null && eventSource.Name == _providerName)
        {
            EnableEvents(eventSource, EventLevel.LogAlways, EventKeywords.All);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventSource.Name != _providerName) return;

        lock (_gate)
        {
            _events.Add(eventData);
        }
    }
}
