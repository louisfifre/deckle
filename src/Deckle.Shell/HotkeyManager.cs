using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell;

// RegisterHotKey takes a layout-dependent VK, so re-resolve and re-register the set on WM_INPUTLANGCHANGE.
public sealed class HotkeyManager : IDisposable
{
    private readonly IntPtr _hwnd;
    private readonly Action<int> _onHotkey;

    // Keep the delegate in a field: the GC would collect it while native code holds the function pointer.
    private NativeMethods.SubclassProc? _subclassDelegate;
    private ScreenSaverNativeMethods.WinEventProc? _desktopSwitchDelegate;
    private IntPtr _desktopSwitchHook;

    private ScreenSaverHotkeyRelay? _relay;

    private static readonly uint RelayedHotkeyMessage =
        ScreenSaverNativeMethods.RegisterWindowMessage("Deckle.ScreenSaverHotkey");

    private bool _disposed;
    private readonly GlobalHotkeyBindings _bindings;
    private IReadOnlyList<GlobalHotkeyBinding> _requested;

    private static readonly UIntPtr SubclassId = new(0x5748_4B45);

    public HotkeyManager(IntPtr hwnd, Action<int> onHotkey, IReadOnlyList<GlobalHotkeyBinding> bindings)
    {
        _hwnd = hwnd;
        _onHotkey = onHotkey;
        _requested = bindings;
        _bindings = new GlobalHotkeyBindings(hwnd, new Win32GlobalHotkeyApi(), OnRelease);
    }

    private static void OnRelease(int id, bool released, int win32Error)
    {
        if (released)
            DeckleShellSource.Log.HotkeyUnregistered(id);
        else
            DeckleShellSource.Log.HotkeyReleaseFailed(id, win32Error);
    }

    public IReadOnlyList<GlobalHotkeyBinding> Bindings => _requested;

    public IReadOnlyList<HotkeyRegistrationFailure> LastFailures { get; private set; } = [];

    public IReadOnlyList<HotkeyRegistrationFailure> Register()
    {
        _subclassDelegate = SubclassCallback;
        if (!NativeMethods.SetWindowSubclass(_hwnd, _subclassDelegate, SubclassId, IntPtr.Zero))
        {
            int error = Marshal.GetLastWin32Error();
            _subclassDelegate = null;
            DeckleShellSource.Log.HotkeySubclassFailed(error);
            throw new InvalidOperationException("The hotkey window subclass could not be installed.");
        }

        _desktopSwitchDelegate = OnDesktopSwitch;
        _desktopSwitchHook = ScreenSaverNativeMethods.SetWinEventHook(
            ScreenSaverNativeMethods.EVENT_SYSTEM_DESKTOPSWITCH, ScreenSaverNativeMethods.EVENT_SYSTEM_DESKTOPSWITCH,
            IntPtr.Zero, _desktopSwitchDelegate, 0, 0, ScreenSaverNativeMethods.WINEVENT_OUTOFCONTEXT);
        if (_desktopSwitchHook == IntPtr.Zero)
        {
            _desktopSwitchDelegate = null;
            DeckleShellSource.Log.ScreenSaverHotkeysFailed("desktop_switch_hook", Marshal.GetLastWin32Error());
        }

        RegisterAll();
        if (_desktopSwitchHook != IntPtr.Zero) FollowInputDesktop();
        return LastFailures;
    }

    public IReadOnlyList<HotkeyRegistrationFailure> Rebind(IReadOnlyList<GlobalHotkeyBinding> bindings)
    {
        _requested = bindings;
        return RegisterAll();
    }

    private IReadOnlyList<HotkeyRegistrationFailure> RegisterAll()
    {
        if (_relay is not null)
        {
            StopRelay("rebind");
            return LastFailures = StartRelay() ?? LastFailures;
        }

        IntPtr hkl = NativeMethods.GetKeyboardLayout(0);
        var resolved = new Dictionary<uint, uint>();

        uint Resolve(uint scanCode)
        {
            uint vk = NativeMethods.MapVirtualKeyExW(scanCode, NativeMethods.MAPVK_VSC_TO_VK_EX, hkl);
            if (vk == 0)
            {
                DeckleShellSource.Log.HotkeyVkResolveFailed(scanCode, hkl.ToInt64());
            }
            resolved[scanCode] = vk;
            return vk;
        }

        IReadOnlyList<HotkeyRegistrationFailure> failures = _bindings.Register(_requested, Resolve);

        foreach (GlobalHotkeyBinding binding in _requested)
        {
            if (failures.Any(failure => failure.Id == binding.Id)) continue;
            DeckleShellSource.Log.HotkeyRegistered(
                binding.Id, binding.ScanCode, resolved[binding.ScanCode], hkl.ToInt64());
        }

        LastFailures = failures;
        return failures;
    }

    private IntPtr SubclassCallback(
        IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam,
        UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == NativeMethods.WM_HOTKEY)
        {
            _onHotkey(wParam.ToInt32());
            return IntPtr.Zero;
        }

        if (uMsg == RelayedHotkeyMessage && RelayedHotkeyMessage != 0)
        {
            _onHotkey(wParam.ToInt32());
            return IntPtr.Zero;
        }

        if (uMsg == NativeMethods.WM_INPUTLANGCHANGE)
        {
            DeckleShellSource.Log.HotkeyLayoutChange();
            IReadOnlyList<HotkeyRegistrationFailure> failures = RegisterAll();
            if (failures.Count > 0)
            {
                DeckleShellSource.Log.HotkeyReregisterFailed(failures.Count, failures[0].Win32Error);
                DeckleShellSource.Log.HotkeyReregisterFailedDetail(string.Join(
                    ", ", failures.Select(failure => $"id={failure.Id} err={failure.Win32Error}")));
            }
        }

        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void OnDesktopSwitch(
        IntPtr hWinEventHook, uint evt, IntPtr hwnd,
        int idObject, int idChild, uint idEventThread, uint dwmsEventTime)
    {
        if (!_disposed) FollowInputDesktop();
    }

    private void FollowInputDesktop()
    {
        string desktop = InputDesktopName();
        bool secure = ScreenSaverSecure();
        bool follow = HotkeyDesktopPolicy.Follows(desktop, secure);
        DeckleShellSource.Log.InputDesktopSwitched(desktop, secure, follow);
        if (follow == _relay is not null) return;

        if (follow)
        {
            if (StartRelay() is { } failures) LastFailures = failures;
        }
        else
        {
            StopRelay("screen_saver_ended");
            RegisterAll();
        }
    }

    private IReadOnlyList<HotkeyRegistrationFailure>? StartRelay()
    {
        _bindings.Unregister();

        IntPtr hkl = NativeMethods.GetKeyboardLayout(0);
        var chords = _requested
            .Select(b => new ScreenSaverHotkeyRelay.Chord(
                b.Id, b.Modifiers,
                NativeMethods.MapVirtualKeyExW(b.ScanCode, NativeMethods.MAPVK_VSC_TO_VK_EX, hkl)))
            .ToList();

        var relay = new ScreenSaverHotkeyRelay(_hwnd, RelayedHotkeyMessage);
        ScreenSaverHotkeyRelay.StartResult result = relay.Start(chords);
        if (!result.Started)
        {
            DeckleShellSource.Log.ScreenSaverHotkeysFailed(result.FailedStep, result.Win32Error);
            RegisterAll();
            return null;
        }

        _relay = relay;
        DeckleShellSource.Log.ScreenSaverHotkeysFollowed(
            (int)relay.ThreadId, chords.Count - result.Failures.Count, result.Failures.Count);
        return result.Failures;
    }

    private void StopRelay(string reason)
    {
        if (_relay is null) return;
        uint threadId = _relay.ThreadId;
        _relay.Dispose();
        if (reason == "screen_saver_ended" && _relay.NudgeOrigin is { } origin)
            ScreenSaverNativeMethods.SetCursorPos(origin.X, origin.Y);
        _relay = null;
        DeckleShellSource.Log.ScreenSaverHotkeysReturned((int)threadId, reason);
    }

    private static string InputDesktopName()
    {
        IntPtr desktop = ScreenSaverNativeMethods.OpenInputDesktop(0, false, ScreenSaverNativeMethods.DESKTOP_READOBJECTS);
        if (desktop == IntPtr.Zero) return "";
        try
        {
            var name = new System.Text.StringBuilder(64);
            return ScreenSaverNativeMethods.GetUserObjectInformation(
                       desktop, ScreenSaverNativeMethods.UOI_NAME, name, name.Capacity * sizeof(char), out _)
                ? name.ToString()
                : "";
        }
        finally
        {
            ScreenSaverNativeMethods.CloseDesktop(desktop);
        }
    }

    private static bool ScreenSaverSecure()
    {
        try
        {
            object? value =
                Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Policies\Microsoft\Windows\Control Panel\Desktop", "ScreenSaverIsSecure", null)
                ?? Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Control Panel\Desktop", "ScreenSaverIsSecure", "0");
            return value?.ToString() != "0";
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_desktopSwitchHook != IntPtr.Zero)
        {
            ScreenSaverNativeMethods.UnhookWinEvent(_desktopSwitchHook);
            _desktopSwitchHook = IntPtr.Zero;
        }
        StopRelay("dispose");

        _bindings.Unregister();

        if (_subclassDelegate is not null)
        {
            if (NativeMethods.RemoveWindowSubclass(_hwnd, _subclassDelegate, SubclassId))
                _subclassDelegate = null;
        }
    }
}
