namespace Deckle.Folders;

// Why a marked file did not go to the Recycle Bin, in the few words a person
// can act on (spec, "Marking files to keep or delete" 5). The view names each
// reason through the resource key Apply_Reason_<reason>.
public enum ApplyFailureReason
{
    // Another program holds the file open.
    InUse,
    // Windows refuses the file to this account, or it is read-only.
    AccessDenied,
    // The file was moved or deleted outside the app since the view was read.
    NoLongerThere,
    // The person pressed Stop before this file's turn.
    Stopped,
    // Anything else the shell reported, or a refusal of the bin itself.
    Other,
}

// One file that stayed where it was, with its reason. Its mark stays on it, so
// applying again retries it.
public sealed record ApplyFailure(string Name, ApplyFailureReason Reason)
{
    public string ResourceKey => "Apply_Reason_" + Reason;

    // Windows error codes reach us as HRESULTs, either the bare code or wrapped
    // as 0x8007xxxx (HRESULT_FROM_WIN32), which is what an exception carries.
    private const int ErrorAccessDenied = 5;
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;

    public static ApplyFailureReason ReasonOf(RecycleOutcome outcome)
    {
        if (outcome.Status == RecycleStatus.NotDone) return ApplyFailureReason.Stopped;
        if (outcome.Status == RecycleStatus.Missing) return ApplyFailureReason.NoLongerThere;

        int code = (outcome.HResult & unchecked((int)0xFFFF0000)) == unchecked((int)0x80070000)
            ? outcome.HResult & 0xFFFF
            : outcome.HResult;
        return code switch
        {
            ErrorSharingViolation or ErrorLockViolation => ApplyFailureReason.InUse,
            ErrorAccessDenied => ApplyFailureReason.AccessDenied,
            ErrorFileNotFound or ErrorPathNotFound => ApplyFailureReason.NoLongerThere,
            _ => ApplyFailureReason.Other,
        };
    }
}
