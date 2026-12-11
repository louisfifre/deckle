namespace Deckle.Diagnostics;

// RegisterApplicationRestart only restarts a process that lived 60 s, goes through a WER dialog, and skips CLR fatal errors
public static class CrashRelaunchPolicy
{
    public const string SupervisedVariable = "DECKLE_SUPERVISED";

    public const string AfterCrashVariable = "DECKLE_AFTER_CRASH";

    public const int MaxRelaunches = 1;

    public static bool MayRelaunch(int relaunchesMade)
        => relaunchesMade < MaxRelaunches;

    public static readonly TimeSpan RelaunchDelay = TimeSpan.FromSeconds(2);

    // A process killed by an unhandled exception exits with that exception's code, which has the high bit set
    public static bool IsCrash(int exitCode)
        => exitCode != -1 && ((uint)exitCode & 0x80000000u) != 0;

    public const int StartupFailedExitCode = unchecked((int)0xE0000001);

    public static string FormatAfterCrash(int exitCode, int relaunchOrdinal)
        => $"{(uint)exitCode:X8}:{relaunchOrdinal}";

    public static bool TryParseAfterCrash(string? value, out uint exitCode, out int relaunchOrdinal)
    {
        exitCode = 0;
        relaunchOrdinal = 0;
        if (string.IsNullOrWhiteSpace(value)) return false;

        string[] parts = value.Split(':');
        return parts.Length == 2
            && uint.TryParse(parts[0], System.Globalization.NumberStyles.AllowHexSpecifier,
                             System.Globalization.CultureInfo.InvariantCulture, out exitCode)
            && int.TryParse(parts[1], System.Globalization.NumberStyles.None,
                            System.Globalization.CultureInfo.InvariantCulture, out relaunchOrdinal);
    }
}
