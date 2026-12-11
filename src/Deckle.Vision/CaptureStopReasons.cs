namespace Deckle.Vision;

public static class CaptureStopReasons
{
    public const string Requested = "requested";

    public const string DeviceLost = "device_lost";

    public const string FrameOwnershipAbandoned = "frame_ownership_abandoned";

    public const string RecreateAbandoned = "recreate_abandoned";

    public const string LoopCrashed = "loop_crashed";
}
