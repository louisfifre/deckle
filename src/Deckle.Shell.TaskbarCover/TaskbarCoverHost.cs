using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell.Foreground;
using Deckle.Shell.TaskbarCover;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

public sealed partial class TaskbarCoverHost : IDisposable
{
    private const string ClassName = "DeckleTaskbarCover";

    private readonly object _stateLock = new();

    private readonly ForegroundWatcher _foreground;

    private readonly Func<bool> _animationsEnabled;

    public TaskbarCoverHost(ForegroundWatcher foreground, Func<bool> animationsEnabled)
    {
        _foreground = foreground;
        _animationsEnabled = animationsEnabled;
    }

    private Thread? _thread;
    private Thread? _defunctThread;
    private uint _threadId;
    // Only a top-level window, even never shown, gets the TaskbarCreated, WM_SETTINGCHANGE and WM_DISPLAYCHANGE broadcasts.
    private IntPtr _hwnd;
    private ushort _classAtom;
    private IntPtr _hInstance;
    private IntPtr _cursorHook;
    private IntPtr _cloakHook;
    private uint _wmTaskbarCreated;

    private NativeMethods.WndProc? _wndProcDelegate;
    private WinEventProc? _cursorHookDelegate;

    private volatile bool _running;

    private volatile int _requestedApproachDip = ApproachDistance.DefaultDip;

    private readonly List<CoverBand> _bands = new();
    private bool _systemSuspended;

    private bool _layoutKnown;
    private bool _layoutFailureLogged;
    private bool _fadeFailureLogged;
    private int _approachDip = ApproachDistance.DefaultDip;
}
