using System.Runtime.InteropServices;

namespace Deckle.Transcription;

internal interface ISystemAwakeRequest
{
    IDisposable Hold();
}

// A power request belongs to its handle, unlike thread-bound SetThreadExecutionState; it does not hold the display.
internal sealed class PowerSystemAwakeRequest : ISystemAwakeRequest
{
    public static readonly PowerSystemAwakeRequest Instance = new();

    internal const string Reason = "Deckle: a transcription is running";

    private PowerSystemAwakeRequest() { }

    public IDisposable Hold() => new Held();

    internal sealed class Held : IDisposable
    {
        private IntPtr _handle;
        private IntPtr _reason;
        private bool _set;

        public Held()
        {
            _reason = Marshal.StringToHGlobalUni(Reason);
            var context = new ReasonContext
            {
                Version = POWER_REQUEST_CONTEXT_VERSION,
                Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING,
                SimpleReasonString = _reason,
            };
            _handle = PowerCreateRequest(ref context);
            if (_handle == INVALID_HANDLE_VALUE) _handle = IntPtr.Zero;
            _set = _handle != IntPtr.Zero && PowerSetRequest(_handle, PowerRequestSystemRequired);
        }

        internal bool IsSet => _set;

        public void Dispose()
        {
            if (_set) PowerClearRequest(_handle, PowerRequestSystemRequired);
            _set = false;
            if (_handle != IntPtr.Zero) CloseHandle(_handle);
            _handle = IntPtr.Zero;
            if (_reason != IntPtr.Zero) Marshal.FreeHGlobal(_reason);
            _reason = IntPtr.Zero;
        }
    }

    private const uint POWER_REQUEST_CONTEXT_VERSION = 0;
    private const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x1;
    private const int PowerRequestSystemRequired = 1;
    private static readonly IntPtr INVALID_HANDLE_VALUE = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;
        public IntPtr SimpleReasonString;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr PowerCreateRequest(ref ReasonContext context);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PowerSetRequest(IntPtr powerRequest, int requestType);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PowerClearRequest(IntPtr powerRequest, int requestType);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}

internal sealed class NoSystemAwakeRequest : ISystemAwakeRequest, IDisposable
{
    public static readonly NoSystemAwakeRequest Instance = new();
    private NoSystemAwakeRequest() { }
    public IDisposable Hold() => this;
    public void Dispose() { }
}
