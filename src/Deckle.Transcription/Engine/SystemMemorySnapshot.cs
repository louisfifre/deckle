using System.Runtime.InteropServices;

namespace Deckle.Transcription;

internal readonly record struct SystemMemorySnapshot(
    long AvailablePhysicalBytes,
    long TotalPhysicalBytes,
    long AvailableCommitBytes,
    long CommitLimitBytes)
{
    public static SystemMemorySnapshot Read()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return default;

        return new SystemMemorySnapshot(
            (long)status.AvailPhys,
            (long)status.TotalPhys,
            (long)status.AvailPageFile,
            (long)status.TotalPageFile);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
