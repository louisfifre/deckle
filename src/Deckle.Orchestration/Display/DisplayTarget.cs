using static Deckle.Orchestration.DisplayConfigNativeMethods;

namespace Deckle.Orchestration;

internal sealed record DisplayTarget(
    string GdiDeviceName,
    string FriendlyName,
    bool HdrSupported,
    bool HdrEnabled,
    LUID AdapterId,
    uint TargetId);
