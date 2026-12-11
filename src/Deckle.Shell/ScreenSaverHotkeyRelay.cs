using System.Runtime.InteropServices;
using static Deckle.Shell.ScreenSaverNativeMethods;

namespace Deckle.Shell;

// A thread that owns a window cannot change desktop; a hotkey fires only for a window of the input desktop.
internal sealed class ScreenSaverHotkeyRelay : IDisposable
{
    public readonly record struct Chord(int Id, uint Modifiers, uint VirtualKey);

    public readonly record struct StartResult(bool Started, string FailedStep, int Win32Error,
        IReadOnlyList<HotkeyRegistrationFailure> Failures);

    private readonly IntPtr _owner;
    private readonly uint _relayMessage;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _desktop;

    public ScreenSaverHotkeyRelay(IntPtr owner, uint relayMessage)
    {
        _owner = owner;
        _relayMessage = relayMessage;
    }

    public uint ThreadId => _threadId;

    public StartResult Start(IReadOnlyList<Chord> chords)
    {
        _desktop = OpenDesktop(HotkeyDesktopPolicy.ScreenSaverDesktop, 0, false,
            DESKTOP_READOBJECTS | DESKTOP_CREATEWINDOW | DESKTOP_WRITEOBJECTS | DESKTOP_JOURNALPLAYBACK);
        if (_desktop == IntPtr.Zero)
            return new(false, "open_desktop", Marshal.GetLastWin32Error(), []);

        StartResult result = default;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(chords, ready, r => result = r))
        {
            IsBackground = true,
            Name = "Deckle screen saver hotkeys",
        };
        _thread.Start();
        ready.Wait();

        if (!result.Started)
        {
            _thread.Join();
            _thread = null;
            CloseDesktop(_desktop);
            _desktop = IntPtr.Zero;
        }
        return result;
    }

    private void Run(IReadOnlyList<Chord> chords, ManualResetEventSlim ready, Action<StartResult> report)
    {
        if (!SetThreadDesktop(_desktop))
        {
            report(new(false, "set_thread_desktop", Marshal.GetLastWin32Error(), []));
            ready.Set();
            return;
        }

        IntPtr window = CreateWindowEx(0, "STATIC", null, 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero)
        {
            report(new(false, "create_window", Marshal.GetLastWin32Error(), []));
            ready.Set();
            return;
        }

        var held = new List<int>();
        var failures = new List<HotkeyRegistrationFailure>();
        foreach (Chord chord in chords)
        {
            if (chord.VirtualKey == 0) { failures.Add(new(chord.Id, 0)); continue; }
            if (Core.NativeMethods.RegisterHotKey(window, chord.Id, chord.Modifiers, chord.VirtualKey))
                held.Add(chord.Id);
            else
                failures.Add(new(chord.Id, Marshal.GetLastWin32Error()));
        }

        _threadId = GetCurrentThreadId();
        report(new(true, "", 0, failures));
        ready.Set();

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            if (msg.message != Core.NativeMethods.WM_HOTKEY) continue;
            NudgeMouse();
            PostMessage(_owner, _relayMessage, msg.wParam, IntPtr.Zero);
        }

        foreach (int id in held) Core.NativeMethods.UnregisterHotKey(window, id);
        DestroyWindow(window);
    }

    // Send one mouse move, not a +1/-1 pair: WM_MOUSEMOVE is built from the cursor position when the screen saver reads.
    private const int NudgeMickeys = 10;

    public Core.POINT? NudgeOrigin { get; private set; }

    private void NudgeMouse()
    {
        if (NudgeOrigin is null && Core.NativeMethods.GetCursorPos(out Core.POINT origin))
            NudgeOrigin = origin;

        var inputs = new[]
        {
            new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dx = NudgeMickeys, dwFlags = MOUSEEVENTF_MOVE } },
        };
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != inputs.Length)
            DeckleShellSource.Log.ScreenSaverDismissFailed(Marshal.GetLastWin32Error());
    }

    public void Dispose()
    {
        if (_thread is null) return;
        PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(TimeSpan.FromSeconds(2));
        _thread = null;
        if (_desktop != IntPtr.Zero) CloseDesktop(_desktop);
        _desktop = IntPtr.Zero;
    }
}
