using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Deckle.Hosting.SelfCheck;

public sealed class SelfCheckPerf
{
    public long StartupReadyMs { get; set; }
    public SelfCheckFootprint? Footprint { get; set; }
    public SelfCheckDictation? Dictation { get; set; }

    public SelfCheckFootprint? FootprintAfterDictation { get; set; }
}

public sealed record SelfCheckFootprint(
    long WorkingSetBytes, long PrivateWorkingSetBytes, long PrivateBytes, int Handles, int Threads)
{
    public static SelfCheckFootprint Read()
    {
        using Process process = Process.GetCurrentProcess();
        process.Refresh();
        long privateWorkingSet = 0;
        var counters = new ProcessMemoryCountersEx2 { Size = (uint)Marshal.SizeOf<ProcessMemoryCountersEx2>() };
        if (K32GetProcessMemoryInfo(process.Handle, ref counters, counters.Size))
            privateWorkingSet = (long)counters.PrivateWorkingSetSize;
        return new SelfCheckFootprint(
            process.WorkingSet64, privateWorkingSet, process.PrivateMemorySize64, process.HandleCount, process.Threads.Count);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCountersEx2
    {
        public uint Size;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo", SetLastError = true)]
    private static extern bool K32GetProcessMemoryInfo(nint process, ref ProcessMemoryCountersEx2 counters, uint size);
}

public sealed record SelfCheckDictation(
    string Outcome, string? Reason, string? Backend, long WallMs, int TextChars)
{
    public const string Ok = "ok";
    public const string Skipped = "skipped";
    public const string Failed = "failed";
}
