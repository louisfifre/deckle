using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Network")]
public sealed class DeckleNetworkSource : DeckleEventSource
{
    public static readonly DeckleNetworkSource Log = new();

    private DeckleNetworkSource() { }

    // Event ids are public in the ETW manifest; never reuse an id after deleting an event
    public const int EvtNetworkStatusChanged      = 1;
    public const int EvtNetworkConnectivityChanged = 2;
    public const int EvtNetworkQueryFailed        = 3;
    public const int EvtNetworkQueryRecovered     = 4;

    [Event(EvtNetworkStatusChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Network,
           Message = "connected={0} | medium={1} | ipv4_count={2} | ipv6_count={3}")]
    public void NetworkStatusChanged(bool connected, string medium, int ipv4_count, int ipv6_count)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Network)) return;
        WriteEvent(EvtNetworkStatusChanged, connected, medium, ipv4_count, ipv6_count);
    }

    [Event(EvtNetworkConnectivityChanged,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)(Keywords.Network | Keywords.Lifecycle),
           Tags = ObservationTags.Milestone,
           Message = "Network connectivity changed")]
    public void NetworkConnectivityChanged(string previous_state, string state, string reason)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)(Keywords.Network | Keywords.Lifecycle))) return;
        WriteEvent(EvtNetworkConnectivityChanged, previous_state, state, reason);
    }

    [Event(EvtNetworkQueryFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Network,
           Message = "A network query failed, so the connection state stays at its last known value\nstage={0} | ex_type={1} | hr=0x{2:X8} | ex_message={3}")]
    public void NetworkQueryFailed(string stage, string ex_type, int hr, string ex_message)
    {
        if (!IsEnabled(EventLevel.Warning, (EventKeywords)Keywords.Network)) return;
        WriteEvent(EvtNetworkQueryFailed, stage, ex_type, hr, ex_message);
    }

    [Event(EvtNetworkQueryRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Network,
           Tags = ObservationTags.Milestone,
           Message = "network query recovered")]
    public void NetworkQueryRecovered(string stage)
    {
        if (!IsEnabled(EventLevel.Informational, (EventKeywords)Keywords.Network)) return;
        WriteEvent(EvtNetworkQueryRecovered, stage);
    }
}

public static class NetworkMedium
{
    public const string Ethernet = "ethernet";
    public const string Wifi     = "wifi";
    public const string Cellular = "cellular";
    public const string Other    = "other";
    public const string None     = "none";
    public const string Unknown  = "unknown";

    public static string FromInterfaceType(uint ianaInterfaceType) => ianaInterfaceType switch
    {
        6          => Ethernet,
        71         => Wifi,
        243 or 244 => Cellular,
        _          => Other,
    };
}

public sealed class NetworkQueryIncidents
{
    public static readonly NetworkQueryIncidents Shared = new();

    private readonly object _gate = new();
    private readonly HashSet<string> _failing = new(StringComparer.Ordinal);

    public void Failed(string stage, Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        lock (_gate)
        {
            if (!_failing.Add(stage)) return;
            DeckleNetworkSource.Log.NetworkQueryFailed(stage, ExceptionTypeName.Of(ex), ex.HResult, ex.Message);
        }
    }

    public void Succeeded(string stage)
    {
        lock (_gate)
        {
            if (_failing.Remove(stage))
                DeckleNetworkSource.Log.NetworkQueryRecovered(stage);
        }
    }
}

public sealed class NetworkConnectivityTracker
{
    public static readonly NetworkConnectivityTracker Shared = new();

    public const string StateUnknown = "unknown";
    public const string StateNone = "none";
    public const string StateLocalAccess = "local_access";
    public const string StateConstrainedInternetAccess = "constrained_internet_access";
    public const string StateInternetAccess = "internet_access";

    public static string StateFromLevel(int level) => level switch
    {
        0 => StateNone,
        1 => StateLocalAccess,
        2 => StateConstrainedInternetAccess,
        3 => StateInternetAccess,
        _ => StateUnknown,
    };

    private readonly object _gate = new();
    private string? _state;
    private string? _profile;

    public bool Observe(string state, string? profileName)
    {
        lock (_gate)
        {
            string previous = _state ?? StateUnknown;
            string reason;
            if (_state is null)
            {
                reason = "startup";
            }
            else if (_state == state)
            {
                _profile = profileName;
                return false;
            }
            else if (_profile is not null && profileName is null)
            {
                reason = "profile_lost";
            }
            else if (_profile is null && profileName is not null)
            {
                reason = "profile_appeared";
            }
            else if (!string.Equals(_profile, profileName, StringComparison.Ordinal))
            {
                reason = "profile_changed";
            }
            else
            {
                reason = "level_changed";
            }

            _state = state;
            _profile = profileName;
            DeckleNetworkSource.Log.NetworkConnectivityChanged(previous, state, reason);
            return true;
        }
    }
}
