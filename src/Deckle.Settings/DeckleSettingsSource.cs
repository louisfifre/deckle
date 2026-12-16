using System.Diagnostics;
using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Settings;

// Event ids are public in the ETW manifest and are never reused.
[EventSource(Name = "Deckle-Settings")]
public sealed partial class DeckleSettingsSource : DeckleEventSource
{
    public static readonly DeckleSettingsSource Log = new();

    public static readonly Stopwatch NavClock = new();

    private DeckleSettingsSource() { }

    public const int EvtBackupSkippedSourceMissing        = 16;
    public const int EvtBackupCreated                     = 17;
    public const int EvtRestoreSkippedSnapshotMissing     = 20;
    public const int EvtRestoredFromBackup                = 21;

    public const int EvtSetupWizardHookNotWired           = 24;
    public const int EvtSetupWindowOpenedFromSettings     = 25;

    public const int EvtNavSelectionChanged               = 28;
    public const int EvtNavSelectionIgnored               = 29;
    public const int EvtNavImpossibleNoTag                = 30;
    public const int EvtNavFailedTypeNotFound             = 31;
    public const int EvtNavSkippedAlreadyCurrent          = 32;
    public const int EvtNavFailedFrameRejected            = 34;
    public const int EvtNavStackTrace                     = 37;
    public const int EvtOpenLogsFromFooter                = 39;

    public const int EvtSettingsLoaded                    = 43;
    public const int EvtSettingsLoadComplete              = 44;
    public const int EvtSettingsLoadWarning               = 45;
    public const int EvtSettingsLoadError                 = 46;

    public const int EvtBackupSkippedSourceMissingDetail  = 53;
    public const int EvtBackupCreatedDetail               = 54;
    public const int EvtRestoreSkippedSnapshotMissingDetail = 57;
    public const int EvtRestoredFromBackupDetail          = 58;
    public const int EvtNavImpossibleNoTagDetail          = 63;
    public const int EvtNavFailedTypeNotFoundDetail       = 64;
    public const int EvtNavStartedDetail                  = 65;
    public const int EvtNavFailedFrameRejectedDetail      = 66;
    public const int EvtNavCompletedDetail                = 67;

    public const int EvtPageReady                         = 71;

    public const int EvtSettingsModuleRegistered          = 72;
    public const int EvtSettingsModuleUnregistered        = 73;

    public const int EvtSearchEntrySkipped                = 74;

    public const int EvtSearchExecuted                    = 75;
    public const int EvtSearchNavigated                   = 76;
    public const int EvtSearchNavigatedDetail             = 77;

    public const int EvtTitleBarLayout                    = 78;
    public const int EvtSearchPresentationChanged         = 79;
    public const int EvtSearchFocusReleased               = 80;

    public const int EvtSettingsModuleParentMissing       = 81;

    public const int EvtBackupFailed                      = 85;
    public const int EvtBackupListFailed                  = 86;
    public const int EvtRestoreFailed                     = 87;
    public const int EvtSetupWindowOpenFailed             = 88;
    public const int EvtNavFailedThrew                    = 89;

    public const int EvtRestoreDeclined                   = 90;
    public const int EvtDataSizeFilesSkippedDetail        = 91;
    public const int EvtCleanupFailedDetail               = 92;

    public const int EvtPageOpened                        = 94;

}
