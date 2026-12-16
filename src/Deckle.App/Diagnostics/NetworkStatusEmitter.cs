using Deckle.Diagnostics;
using Windows.Networking;
using Windows.Networking.Connectivity;

namespace Deckle.App;

internal static class NetworkStatusEmitter
{
    private static int _started;

    public static void Start()
    {
        if (System.Threading.Interlocked.Exchange(ref _started, 1) != 0) return;

        NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
        EmitCurrent();
    }

    private static void OnNetworkStatusChanged(object sender) => EmitCurrent();

    private static void EmitCurrent()
    {
        NetworkQueryIncidents incidents = NetworkQueryIncidents.Shared;

        ConnectionProfile? profile;
        try
        {
            profile = NetworkInformation.GetInternetConnectionProfile();
            incidents.Succeeded("connection_profile");
        }
        catch (Exception ex)
        {
            incidents.Failed("connection_profile", ex);
            return;
        }

        string state = NetworkConnectivityTracker.StateNone;
        string? profileName = null;
        if (profile is not null)
        {
            try
            {
                state = NetworkConnectivityTracker.StateFromLevel((int)profile.GetNetworkConnectivityLevel());
                profileName = profile.ProfileName;
                incidents.Succeeded("connectivity_level");
            }
            catch (Exception ex)
            {
                incidents.Failed("connectivity_level", ex);
                return;
            }
        }

        NetworkConnectivityTracker.Shared.Observe(state, profileName);

        if (!DeckleNetworkSource.Log.IsEnabled(
                System.Diagnostics.Tracing.EventLevel.Verbose,
                (System.Diagnostics.Tracing.EventKeywords)Keywords.Network))
        {
            return;
        }

        string medium = profile is null ? NetworkMedium.None : ReadMedium(profile, incidents);

        int ipv4 = 0, ipv6 = 0;
        try
        {
            foreach (HostName host in NetworkInformation.GetHostNames())
            {
                switch (host.Type)
                {
                    case HostNameType.Ipv4: ipv4++; break;
                    case HostNameType.Ipv6: ipv6++; break;
                }
            }
            incidents.Succeeded("host_names");
        }
        catch (Exception ex)
        {
            ipv4 = ipv6 = -1;
            incidents.Failed("host_names", ex);
        }

        bool connected = state == NetworkConnectivityTracker.StateInternetAccess;
        DeckleNetworkSource.Log.NetworkStatusChanged(connected, medium, ipv4, ipv6);
    }

    private static string ReadMedium(ConnectionProfile profile, NetworkQueryIncidents incidents)
    {
        try
        {
            NetworkAdapter? adapter = profile.NetworkAdapter;
            string medium = adapter is null
                ? NetworkMedium.Other
                : NetworkMedium.FromInterfaceType(adapter.IanaInterfaceType);
            incidents.Succeeded("medium");
            return medium;
        }
        catch (Exception ex)
        {
            incidents.Failed("medium", ex);
            return NetworkMedium.Unknown;
        }
    }
}
