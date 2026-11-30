using System.Runtime.InteropServices;

namespace Deckle.Transcription;

// Keeps the computer from going to sleep on its idle timer while something
// holds it; the screen stays free to turn off. The engine holds it for the
// life of a dictation's worker and of a file batch's worker (WorkerRun,
// FileWorkerRun).
internal interface ISystemAwakeRequest
{
    // Held until the returned object is disposed.
    IDisposable Hold();
}

// The Windows power request: PowerCreateRequest, then PowerSetRequest with
// PowerRequestSystemRequired ("the system continues to run instead of entering
// sleep after a period of user inactivity"). Chosen over SetThreadExecutionState
// because that one is bound to the thread that calls it, while a power request
// belongs to its handle, and its reason string shows in `powercfg /requests`.
// It does not hold the display, and Windows ends it when the user puts the
// computer to sleep themself (power button, lid, Start > Sleep).
//
// A request that cannot be created or set is let go silently: the dictation
// matters more than the guard, and it runs on without it.
internal sealed class PowerSystemAwakeRequest : ISystemAwakeRequest
{
    public static readonly PowerSystemAwakeRequest Instance = new();

    // The non-localizable simple string of REASON_CONTEXT, as Windows shows it.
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

        // True once Windows holds the request; read by the test that calls the
        // real API.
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

    // REASON_CONTEXT in its simple-string form: the union's first member only.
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

// Holds nothing: the default of the engine's test constructor, so a test never
// touches the machine's power state unless it asks to.
internal sealed class NoSystemAwakeRequest : ISystemAwakeRequest, IDisposable
{
    public static readonly NoSystemAwakeRequest Instance = new();
    private NoSystemAwakeRequest() { }
    public IDisposable Hold() => this;
    public void Dispose() { }
}
