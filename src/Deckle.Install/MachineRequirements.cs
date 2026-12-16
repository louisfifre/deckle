using System.Runtime.InteropServices;

namespace Deckle.Install;

public enum MachineRefusal
{
    None,
    UnsupportedArchitecture,
    MissingAvx2,
    WindowsTooOld,
}

public static class MachineRequirements
{
    // First Windows 11 build; Windows 10 never went past build 19045.
    public const int MinimumWindowsBuild = 22000;

    public static MachineRefusal Check(Architecture osArchitecture, bool avx2Supported, int windowsBuild)
    {
        if (osArchitecture != Architecture.X64) return MachineRefusal.UnsupportedArchitecture;
        if (!avx2Supported) return MachineRefusal.MissingAvx2;
        if (windowsBuild < MinimumWindowsBuild) return MachineRefusal.WindowsTooOld;
        return MachineRefusal.None;
    }

    public static MachineRefusal CheckThisMachine() => Check(
        RuntimeInformation.OSArchitecture,
        System.Runtime.Intrinsics.X86.Avx2.IsSupported,
        Environment.OSVersion.Version.Build);
}
