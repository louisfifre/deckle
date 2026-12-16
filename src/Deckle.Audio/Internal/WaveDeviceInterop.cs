using System.Runtime.InteropServices;

namespace Deckle.Audio.Internal;

internal readonly record struct WaveDeviceIdentity(int DeviceId, string Name, bool IsDefault)
{
    public const string UnknownName = "unknown";

    public static WaveDeviceIdentity Unresolved(int requestedDeviceId)
        => new(requestedDeviceId, UnknownName, requestedDeviceId < 0);
}

internal static class WaveDeviceInterop
{
    public const uint WAVE_MAPPER = 0xFFFFFFFF;

    private const uint DRVM_MAPPER_PREFERRED_GET = 0x2015;

    private static readonly System.IntPtr MapperHandle = new(0xFFFFFFFFL);

    [DllImport("winmm.dll")]
    private static extern uint waveOutMessage(System.IntPtr hwo, uint uMsg, out uint dw1, out uint dw2);

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern uint waveOutGetDevCapsW(uint uDeviceID, ref WAVEOUTCAPSW pwoc, uint cbwoc);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WAVEOUTCAPSW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
        public uint dwSupport;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateEventW", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern System.IntPtr CreateEvent(
        System.IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string? lpName);

    public static WaveDeviceIdentity ResolvePlayback()
    {
        if (waveOutMessage(MapperHandle, DRVM_MAPPER_PREFERRED_GET, out uint id, out _) != 0)
            return new WaveDeviceIdentity(-1, WaveDeviceIdentity.UnknownName, IsDefault: true);

        var caps = new WAVEOUTCAPSW();
        string name = waveOutGetDevCapsW(id, ref caps, (uint)Marshal.SizeOf<WAVEOUTCAPSW>()) == 0
                      && !string.IsNullOrWhiteSpace(caps.szPname)
            ? caps.szPname.Trim()
            : WaveDeviceIdentity.UnknownName;
        return new WaveDeviceIdentity((int)id, name, IsDefault: true);
    }

    public static string MmsysName(uint err) => err switch
    {
        0  => "MMSYSERR_NOERROR",
        1  => "MMSYSERR_ERROR",
        2  => "MMSYSERR_BADDEVICEID",
        3  => "MMSYSERR_NOTENABLED",
        4  => "MMSYSERR_ALLOCATED",
        5  => "MMSYSERR_INVALHANDLE",
        6  => "MMSYSERR_NODRIVER",
        7  => "MMSYSERR_NOMEM",
        8  => "MMSYSERR_NOTSUPPORTED",
        10 => "MMSYSERR_INVALFLAG",
        11 => "MMSYSERR_INVALPARAM",
        12 => "MMSYSERR_HANDLEBUSY",
        32 => "WAVERR_BADFORMAT",
        33 => "WAVERR_STILLPLAYING",
        34 => "WAVERR_UNPREPARED",
        35 => "WAVERR_SYNC",
        _  => "MMSYSERR_UNKNOWN",
    };
}
