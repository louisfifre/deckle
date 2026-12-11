namespace Deckle.Folders;

public enum ApplyFailureReason
{
    InUse,
    AccessDenied,
    NoLongerThere,
    Stopped,
    Other,
}

public sealed record ApplyFailure(string Name, ApplyFailureReason Reason)
{
    public string ResourceKey => "Apply_Reason_" + Reason;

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
