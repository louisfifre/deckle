using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Setup;

[EventSource(Name = "Deckle-Setup")]
public sealed partial class DeckleSetupSource : DeckleEventSource
{
    public static readonly DeckleSetupSource Log = new();

    private DeckleSetupSource() { }

    // Event IDs are public in the ETW manifest; never reuse an id after deleting an event.
    public const int EvtWindowOpened               = 6;
    public const int EvtWindowClosing              = 7;
    public const int EvtItemInstalled              = 16;
    public const int EvtItemCancelled              = 18;
    public const int EvtSummaryShown               = 19;
    public const int EvtWindowClosingDetail        = 21;
    public const int EvtItemInstalledDetail        = 29;
    public const int EvtItemCancelledDetail        = 31;
    public const int EvtSummaryShownDetail         = 32;
    public const int EvtFoldersChosen              = 33;
    public const int EvtFoldersChosenDetail        = 34;
    public const int EvtDeployCompleted            = 35;
    public const int EvtDeployCompletedDetail      = 36;
    public const int EvtUpdateUpToDate             = 40;
    public const int EvtUpdateAvailable            = 41;
    public const int EvtUpdateCheckDetail          = 42;
    public const int EvtUpdateCheckSkippedDetail   = 45;
    public const int EvtUpdateDownloadStarted      = 46;
    public const int EvtUpdateDownloadStartedDetail = 47;
    public const int EvtUpdateHandoff              = 50;
    public const int EvtUpdateHandoffDetail        = 51;
    public const int EvtRelocateStarted            = 52;
    public const int EvtRelocateStartedDetail      = 53;
    public const int EvtRelocateCompleted          = 54;
    public const int EvtRelocateCompletedDetail    = 55;
    public const int EvtItemStarted                = 59;
    public const int EvtItemSkippedDetail          = 60;
    public const int EvtItemDownloadFailed         = 61;
    public const int EvtDeployStarted              = 62;
    public const int EvtDeployFailed               = 63;
    public const int EvtDeployBlockedByRunningApp  = 64;
    public const int EvtUpdateCheckFailed          = 65;
    public const int EvtUpdateDownloadFailed       = 66;
    public const int EvtUpdateDownloadCompleted    = 67;
    public const int EvtUpdateDownloadCancelled    = 68;
    public const int EvtRelocateFailed             = 69;
    public const int EvtRelocateInsufficientSpaceDetail = 70;
    public const int EvtRelocateCancelled          = 71;
    public const int EvtBestEffortFailedDetail     = 72;
    public const int EvtPredecessorWaitTimedOut    = 73;
    public const int EvtChildProcessLaunchedDetail = 74;
    public const int EvtRelocateFilesSkipped       = 77;
    public const int EvtPredecessorWaitFailed      = 78;

}
