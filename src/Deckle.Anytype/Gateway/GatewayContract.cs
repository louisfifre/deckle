namespace Deckle.Anytype;

public static class GatewayContract
{
    public const int Port = 33255;

    public const string ExecutableName = "Deckle.Anytype.Gateway.exe";

    public const string PayloadFolderName = "Gateway";

    public const string InstanceMutexName = @"Local\Deckle.Anytype.Gateway";

    public const string DeletionApprovalPipeName = "Deckle.Anytype.DeletionApproval";

    public static string StopEventName(int processId) => $@"Local\Deckle.Anytype.Gateway.Stop.{processId}";

    public const string HealthPath = "/health";
    public const string KeyFingerprintProperty = "keyFingerprint";

    public static class ExitCodes
    {
        public const int Stopped = 0;
        public const int AlreadyRunning = 2;
        public const int NotProvisioned = 3;
        public const int ListenFailed = 4;
        public const int Faulted = 5;
    }
}
