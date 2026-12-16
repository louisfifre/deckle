using System.Runtime.InteropServices;

namespace Deckle.Hud;

// A window created, shown or brought forward can land above a visible HUD
// surface (TopmostIntrusion). Creation is the earliest of the three: WinUI's
// windows take their place above the topmost band there, still hidden, so a
// reassert then keeps them below before they ever show. Out-of-context hooks
// deliver on the thread that creates the guard, which must pump messages.
public sealed class TopmostGuard : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_OBJECT_CREATE = 0x8000;
    private const uint EVENT_OBJECT_SHOW = 0x8002;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const int OBJID_WINDOW = 0;
    private const int CHILDID_SELF = 0;

    private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    private readonly Action _keepOnTop;
    private readonly WinEventProc _proc;
    private readonly IntPtr[] _hooks;

    public TopmostGuard(Action keepOnTop)
    {
        _keepOnTop = keepOnTop;
        _proc = OnEvent;
        _hooks =
        [
            SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT),
            SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_CREATE, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT),
            SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT),
        ];
    }

    private void OnEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != OBJID_WINDOW || idChild != CHILDID_SELF || hwnd == IntPtr.Zero) return;
        if (GetAncestor(hwnd, GA_ROOT) != hwnd) return;
        if (TopmostReassert.IsTopmost(hwnd)) return;
        _keepOnTop();
    }

    public void Dispose()
    {
        for (int i = 0; i < _hooks.Length; i++)
        {
            if (_hooks[i] != IntPtr.Zero) UnhookWinEvent(_hooks[i]);
            _hooks[i] = IntPtr.Zero;
        }
    }

    private const uint GA_ROOT = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc proc, uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
}
