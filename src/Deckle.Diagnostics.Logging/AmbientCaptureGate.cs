using Deckle.Diagnostics;

namespace Deckle.Diagnostics.Logging;

public static class AmbientCaptureGate
{
    public static bool IsActive
        => OperationalLogAdmission.IsActive(OperationalLogActivity.Ambient);

    public static void SetActive(bool active)
        => OperationalLogAdmission.SetActive(OperationalLogActivity.Ambient, active);
}
