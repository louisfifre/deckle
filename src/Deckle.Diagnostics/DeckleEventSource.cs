using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

public abstract class DeckleEventSource : EventSource
{
    private static string? _sessionId;
    private static readonly object _sessionLock = new();

    public static string SessionId
    {
        get
        {
            if (_sessionId is not null) return _sessionId;
            lock (_sessionLock)
            {
                if (_sessionId is null)
                {
                    int suffix = System.Random.Shared.Next(0, 0x10000);
                    _sessionId = System.DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
                               + "-"
                               + suffix.ToString("x4", System.Globalization.CultureInfo.InvariantCulture);
                }
                return _sessionId;
            }
        }
    }

    protected DeckleEventSource()
        : base(EventSourceSettings.EtwSelfDescribingEventFormat)
    {
    }
}
