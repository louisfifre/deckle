using System.Runtime.InteropServices;
using System.Diagnostics.Tracing;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Input;

namespace Deckle.Input;

// Raw Input cannot see the clicks Windows synthesizes for a Precision Touchpad, so a WH_MOUSE_LL hook is needed.
// The mouse is one Raw Input resource per process: only one window receives it, the last registered wins.
// SetWinEventHook with WINEVENT_OUTOFCONTEXT runs its callbacks on the installing thread's message pump.
public sealed partial class KeyboardInputHost : IDisposable, IKeyboardInputHost
{
    private const string ClassName = "DeckleKeyboardHost";
    private const double RollupPeriodMs = 30_000;

    private const uint WM_APP_DRAIN = 0x8000;
    private const uint WM_APP_POINTER_DOWN = 0x8001;
    private const uint WM_APP_WHEEL_OBSERVATION = 0x8002;

    private readonly object _stateLock = new();
    private readonly MouseInteractionRouter _mouseInteractions;
    private readonly WheelEventQueue _hookWheelEvents = new();
    private readonly WheelObservationBuffer _wheelObservations = new();

    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hwnd;
    private ushort _classAtom;
    private IntPtr _hInstance;
    private NativeMethods.WndProc? _wndProcDelegate;
    private WinEventInterop.WinEventDelegate? _winEventDelegate;
    private LowLevelMouseHookInterop.LowLevelMouseProc? _mouseHookDelegate;
    private IntPtr _foregroundHook;
    private IntPtr _focusHook;
    private IntPtr _mouseHook;
    private IWheelInterceptor? _wheelInterceptor;
    private bool _wheelObservationTimerScheduled;
    private readonly FocusEventCoalescer _focusEvents = new();

    private IntPtr _rawBuffer;
    private int _rawBufferSize;
    private bool _rawInputRegistered;

    private double _rollupStartMs = -1;
    private int _rollupKeys;
    private int _rollupInjectedFiltered;
    private int _rollupPointerDowns;
    private int _rollupWheel;
    private int _rollupFocusChanges;

    private int _refCount;

    private string _pumpFailure = "";

    public KeyboardInputHost()
    {
        _mouseInteractions = new MouseInteractionRouter(
            QueuePointerInteraction,
            PublishPointerInteraction,
            PublishWheelInteraction);
    }

    public event Action<KeyboardKeyEvent>? KeyReceived;

    public event Action? PointerInteraction;

    public event Action<MouseWheelEvent>? WheelObserved;

    public event Action? FocusChanged;

    public event Action? DrainRequested;

    public void SetWheelInterceptor(IWheelInterceptor? interceptor) =>
        Volatile.Write(ref _wheelInterceptor, interceptor);

    public bool IsWheelInterceptionAvailable => Volatile.Read(ref _mouseHook) != IntPtr.Zero;

}
