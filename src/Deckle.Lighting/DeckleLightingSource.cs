using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Lighting;

[EventSource(Name = "Deckle-Lighting")]
public sealed partial class DeckleLightingSource : DeckleEventSource
{
    public static readonly DeckleLightingSource Log = new();

    private DeckleLightingSource() { }

    // Event ids are public in the ETW manifest: never reuse one after deleting an event.

    public const int EvtDiscoveryStarted          = 1;
    public const int EvtDiscoveryStartedDetail    = 2;
    public const int EvtDiscoveryFound            = 3;
    public const int EvtDiscoveryBridgeFound      = 4;

    public const int EvtPairingStarted            = 6;
    public const int EvtPairingStartedDetail      = 7;
    public const int EvtBridgePaired              = 8;
    public const int EvtPairingWaiting            = 10;

    public const int EvtListingGroups             = 15;
    public const int EvtBridgeReturnedNoGroups    = 16;
    public const int EvtGroupsListed              = 17;
    public const int EvtGroupListed               = 18;

    public const int EvtPushColorOff              = 20;
    public const int EvtPushColor                 = 21;

    public const int EvtListingEntertainmentConfigs = 22;
    public const int EvtEntertainmentEmpty        = 23;
    public const int EvtEntertainmentV2Catalog    = 24;
    public const int EvtEntertainmentListed       = 25;
    public const int EvtEntertainmentArea         = 26;
    public const int EvtPlacementListed           = 27;

    public const int EvtLightIdentified           = 30;

    public const int EvtListingLightsInGroup      = 31;
    public const int EvtLightsListedEmpty         = 32;
    public const int EvtBridgeReturnedNoLights    = 33;
    public const int EvtLightsListed              = 34;
    public const int EvtLightListed               = 35;

    public const int EvtDiscoveryFoundDetail        = 41;
    public const int EvtBridgePairedDetail2         = 43;
    public const int EvtListingLightsInGroupDetail  = 50;
    public const int EvtBridgeReturnedNoLightsDetail = 51;
    public const int EvtEntertainmentStreamingStarting = 54;
    public const int EvtEntertainmentStreamingStartingDetail = 55;
    public const int EvtEntertainmentStreamPrimed = 57;
    public const int EvtEntertainmentTransportConnecting = 58;
    public const int EvtEntertainmentPrePrimeStarting = 59;
    public const int EvtEntertainmentPrePrimeDetail = 60;
    public const int EvtLocalDiscoveryStarted = 63;
    public const int EvtLocalDiscoveryStartedDetail = 64;
    public const int EvtLocalDiscoveryCompleted = 65;
    public const int EvtLocalDiscoveryCompletedDetail = 66;
    public const int EvtDiscoveryFailed = 73;
    public const int EvtLocalDiscoveryFailed = 74;
    public const int EvtPairingRejected = 75;
    public const int EvtBridgeUnreachable = 76;
    public const int EvtPairingHttpError = 77;
    public const int EvtPairingTimedOut = 78;
    public const int EvtSetColorFailed = 79;
    public const int EvtClipV2RequestFailed = 80;
    public const int EvtIdentifyFailed = 81;
    public const int EvtEntertainmentPrePrimeFailed = 83;
    public const int EvtEntertainmentTransportConnected = 86;
    public const int EvtEntertainmentConnectFailed = 87;
    public const int EvtEntertainmentConnectCancelled = 88;
    public const int EvtEntertainmentSessionClosed = 89;
    public const int EvtEntertainmentStreamingStopFailed = 90;
    public const int EvtLightOutputSelected = 91;
    public const int EvtHueStepFailedDetail = 92;
    public const int EvtEntertainmentLightStatesCapturedDetail = 94;
    public const int EvtEntertainmentLightStatesCaptureFailed = 95;
    public const int EvtEntertainmentLightStatesRestored = 96;
    public const int EvtEntertainmentLightRestoreFailed = 97;

    [NonEvent]
    internal bool IsHueDetailEnabled(Keywords keywords)
        => OperationalLogAdmission.IsScopedDetailEnabled(
            OperationalLogActivity.Ambient,
            this,
            EventLevel.Verbose,
            (EventKeywords)keywords);

    [Event(EvtHueStepFailedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)(Keywords.Pipeline | Keywords.Resource),
           Message = "step={0} | ex_type={1} | ex_message={2}")]
    public void HueStepFailedDetail(string step, string ex_type, string ex_message)
    {
        if (!IsHueDetailEnabled(Keywords.Pipeline | Keywords.Resource)) return;
        WriteEvent(EvtHueStepFailedDetail, step, ex_type, ex_message);
    }
}
