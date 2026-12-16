using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Lighting.Ambient;

[EventSource(Name = "Deckle-Ambient")]
public sealed partial class DeckleAmbientSource : DeckleEventSource
{
    public static readonly DeckleAmbientSource Log = new();

    private DeckleAmbientSource() { }

    [NonEvent]
    private bool IsAmbientDetailEnabled(EventLevel level, EventKeywords keywords)
        => OperationalLogAdmission.IsDetailEnabled(
            OperationalLogActivity.Ambient, this, level, keywords);

    // Event ids are public in the ETW manifest: never reuse one after deleting an event.

    public const int EvtPipelineStarted               = 1;
    public const int EvtPipelineStartDetail           = 2;
    public const int EvtPushGroup                     = 10;
    public const int EvtPushMulti                     = 12;
    public const int EvtBridgePairingStored           = 16;
    public const int EvtBridgeRestoreSkipped          = 17;
    public const int EvtBridgeForgotten               = 19;
    public const int EvtSettingsLoadWarning           = 24;
    public const int EvtSettingsLoadError             = 25;
    public const int EvtPipelinePerLightConfig        = 30;
    public const int EvtSamplerRebuilt                = 33;

    public const int EvtBridgePairingStoredDetail       = 42;
    public const int EvtBridgeRestoredFromSettingsDetail = 43;
    public const int EvtSamplerRebuiltDetail            = 47;
    public const int EvtPipelineStarting                = 50;
    public const int EvtPipelineStopping                = 51;
    public const int EvtPushRecovered                   = 53;
    public const int EvtPushEpisodeDetail               = 54;
    public const int EvtFrameProcessingRecovered        = 57;
    public const int EvtFrameProcessingEpisodeDetail    = 59;
    public const int EvtBridgeEndpointRecovered         = 60;
    public const int EvtBridgeEndpointRecoveredDetail   = 61;
    public const int EvtBridgeEndpointRecoveryFailedDetail = 63;
    public const int EvtPipelineRestartDetail           = 64;

    public const int EvtTuningChanged                   = 65;

    public const int EvtLightsResolved                  = 70;
    public const int EvtEntertainmentAreaMatched        = 73;
    public const int EvtZoneSuggested                   = 74;
    public const int EvtLightZoneUpdated                = 75;
    public const int EvtLightZoneUpdatedDetail          = 76;
    public const int EvtLightBrightnessChanged          = 77;

    public const int EvtPipelineStartFailed             = 78;
    public const int EvtPipelineStartCancelled          = 79;
    public const int EvtPipelineStopped                 = 80;
    public const int EvtPushLoopCrashed                 = 82;
    public const int EvtStateChangedSubscriberThrew     = 83;
    public const int EvtHeartbeat                       = 85;
    public const int EvtBridgeAutoRestoreFailed         = 86;
    public const int EvtAmbientPagePairFailed           = 87;
    public const int EvtAmbientPageListGroupsFailed     = 88;
    public const int EvtSamplerRebuildFailed            = 90;
    public const int EvtPushIncidentOpened              = 91;
    public const int EvtPushRejected                    = 92;
    public const int EvtFrameProcessingIncidentOpened   = 93;
    public const int EvtFrameProcessingFailed           = 94;
    public const int EvtBridgeEndpointRecoveryFailed    = 95;
    public const int EvtLightCallFailed                 = 96;
    public const int EvtPushAttemptFailedDetail         = 97;
    public const int EvtResourceReleaseFailed           = 98;
    public const int EvtPipelineStepFailedDetail        = 99;
    public const int EvtBridgeEndpointRecoveryStarting  = 100;
    public const int EvtBridgeCandidateRejectedDetail   = 101;
    public const int EvtBridgeRestoredFromSettings      = 102;
    public const int EvtCaptureLost                     = 103;
    public const int EvtPipelineIncidentAbandoned       = 104;
    public const int EvtPipelineAbortIgnoredDetail      = 105;

    public const int EvtPreviewScanStarting             = 107;
    public const int EvtPreviewScanStartFailed          = 108;
    public const int EvtPreviewScanStopped              = 109;
    public const int EvtPreviewScanSkipped              = 110;
    public const int EvtCaptureRateChosen               = 111;
    public const int EvtTuningProfileSaved              = 112;
    public const int EvtTuningProfileApplied            = 113;
    public const int EvtTuningProfileDeleted            = 114;
}
