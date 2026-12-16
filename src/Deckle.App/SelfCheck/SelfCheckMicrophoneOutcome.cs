using Deckle.Audio;
using Deckle.Hosting.SelfCheck;

namespace Deckle.App.SelfCheck;

internal static class SelfCheckMicrophoneOutcome
{
    public static SelfCheckMicrophone From(
        bool ok, string? stage, MicErrorKind kind, string errorName, string errorCode)
    {
        if (ok) return new(SelfCheckMicrophone.Ok, null, "OK", "0");

        string outcome = stage switch
        {
            "load" => SelfCheckMicrophone.LoadFailed,
            "initialize" => SelfCheckMicrophone.InitializeFailed,
            _ => kind switch
            {
                MicErrorKind.NotDetected => SelfCheckMicrophone.DeviceMissing,
                MicErrorKind.InUse => SelfCheckMicrophone.DeviceBusy,
                _ => SelfCheckMicrophone.DeviceRefused,
            },
        };
        return new(outcome, stage, errorName, errorCode);
    }
}
