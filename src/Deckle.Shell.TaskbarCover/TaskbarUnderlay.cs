using System.Runtime.InteropServices;
using Deckle.Core;
using static Deckle.Shell.TaskbarCover.TaskbarCoverNativeMethods;

namespace Deckle.Shell.TaskbarCover;

// Windows hides an owned window via WM_SHOWWINDOW, keeps it on its owner's desktop, reads the owner at creation only.
internal sealed class TaskbarUnderlay : IDisposable
{
    private const byte BlurTint = 0x99;
    private const byte PlainTint = 0xFF;

    private readonly string _className;
    private readonly IntPtr _hInstance;
    private readonly List<Strip> _strips = [];
    private bool _blurRefused;

    public IntPtr App { get; private set; }
    public bool Visible => App != IntPtr.Zero;
    public uint Color { get; private set; } = uint.MaxValue;
    public bool EdgeVaried { get; set; }
    public bool Animating => _strips.Exists(s => s.Fade.Moving);

    public TaskbarUnderlay(string className, IntPtr hInstance)
    {
        _className = className;
        _hInstance = hInstance;
    }

    public int Update(IntPtr app, NativeMethods.RECT rect, uint color, bool blur, bool animate, bool desktopsShown)
    {
        int error = 0;
        if (app != IntPtr.Zero && _strips.Find(s => s.Owner == app) is null)
        {
            var created = Strip.Create(_className, _hInstance, app, out error);
            if (created is null) app = IntPtr.Zero;
            else _strips.Add(created);
        }
        App = app;
        if (app != IntPtr.Zero) Color = color;

        long now = Environment.TickCount64;
        for (int i = _strips.Count - 1; i >= 0; i--)
        {
            var strip = _strips[i];
            if (!IsWindow(strip.Hwnd))
            {
                strip.Release();
                _strips.RemoveAt(i);
                continue;
            }

            UnderlayLook target;
            bool keep;
            if (strip.Owner == app)
            {
                strip.Parked = null;
                strip.Place(rect);
                target = new UnderlayLook(255, color, blur && !_blurRefused ? BlurTint : PlainTint);
                keep = true;
            }
            else if (OnHiddenDesktop(strip.Owner))
            {
                strip.Parked ??= strip.Fade.Shown.Alpha > 0;
                target = strip.Fade.Target with { Alpha = strip.Parked.Value && desktopsShown ? (byte)255 : (byte)0 };
                keep = true;
            }
            else
            {
                strip.Parked = null;
                target = strip.Fade.Target with { Alpha = 0 };
                keep = false;
            }

            strip.Fade.MoveTo(target, animate, now);
            if (!strip.Paint()) _blurRefused = true;
            if (!keep && strip.Gone) Drop(i);
        }
        return error;
    }

    public void Tick(long now)
    {
        for (int i = _strips.Count - 1; i >= 0; i--)
        {
            var strip = _strips[i];
            strip.Fade.Tick(now);
            strip.Paint();
            if (strip.Gone && strip.Owner != App && strip.Parked is null) Drop(i);
        }
    }

    private void Drop(int i)
    {
        _strips[i].Destroy();
        _strips.RemoveAt(i);
    }

    private static bool OnHiddenDesktop(IntPtr app)
        => IsWindow(app) && IsZoomed(app) && !IsIconic(app)
           && DwmGetWindowAttribute(app, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0
           && (cloaked & DWM_CLOAKED_SHELL) != 0;

    public bool TryPaint(IntPtr hwnd, IntPtr hdc)
    {
        var strip = _strips.Find(s => s.Hwnd == hwnd);
        if (strip is null) return false;
        strip.Erase(hdc);
        return true;
    }

    public void Dispose()
    {
        foreach (var strip in _strips) strip.Destroy();
        _strips.Clear();
        App = IntPtr.Zero;
    }

    private sealed class Strip
    {
        public IntPtr Hwnd { get; private init; }
        public IntPtr Owner { get; private init; }
        public UnderlayFade Fade { get; } = new();
        public bool? Parked { get; set; }
        public bool Gone => Fade.Shown.Alpha == 0 && !Fade.Moving;
        private UnderlayLook _painted;
        private bool _accentOn;
        private IntPtr _brush;
        private NativeMethods.RECT _rect;

        public static Strip? Create(string className, IntPtr hInstance, IntPtr owner, out int error)
        {
            IntPtr hwnd = NativeMethods.CreateWindowEx(
                dwExStyle:    NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE
                            | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT,
                lpClassName:  className,
                lpWindowName: null,
                dwStyle:      WS_POPUP,
                x: 0, y: 0, nWidth: 0, nHeight: 0,
                hWndParent:   owner,
                hMenu:        IntPtr.Zero,
                hInstance:    hInstance,
                lpParam:      IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
            {
                error = Marshal.GetLastWin32Error();
                return null;
            }
            error = 0;

            uint corner = DWMWCP_DONOTROUND;
            NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(uint));
            uint noTransitions = 1;
            NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_TRANSITIONS_FORCEDISABLED, ref noTransitions, sizeof(uint));
            NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 0, NativeMethods.LWA_ALPHA);
            return new Strip { Hwnd = hwnd, Owner = owner };
        }

        public void Place(NativeMethods.RECT r)
        {
            if (r.left == _rect.left && r.top == _rect.top && r.right == _rect.right && r.bottom == _rect.bottom) return;
            _rect = r;
            NativeMethods.SetWindowPos(Hwnd, IntPtr.Zero, r.left, r.top, r.right - r.left, r.bottom - r.top,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_SHOWWINDOW);
        }

        public bool Paint()
        {
            var look = Fade.Shown;
            if (look == _painted && _brush != IntPtr.Zero) return true;
            bool accepted = true;
            if (look.Color != _painted.Color || _brush == IntPtr.Zero)
            {
                if (_brush != IntPtr.Zero) DeleteObject(_brush);
                _brush = CreateSolidBrush(look.Color);
            }
            bool accent = look.Tint < PlainTint;
            if (accent && (!_accentOn || look.Tint != _painted.Tint || look.Color != _painted.Color))
            {
                _accentOn = SetAccent(ACCENT_ENABLE_ACRYLICBLURBEHIND, (uint)look.Tint << 24 | look.Color);
                accepted = _accentOn;
            }
            else if (!accent && _accentOn)
            {
                SetAccent(ACCENT_DISABLED, 0);
                _accentOn = false;
            }
            if (look.Color != _painted.Color || accent != (_painted.Tint < PlainTint) || _painted.Alpha == 0)
                InvalidateRect(Hwnd, IntPtr.Zero, true);
            if (look.Alpha != _painted.Alpha)
                NativeMethods.SetLayeredWindowAttributes(Hwnd, 0, look.Alpha, NativeMethods.LWA_ALPHA);
            _painted = look;
            return accepted;
        }

        // Under the accent blur the strip is erased black, which the accent draws as see-through.
        public void Erase(IntPtr hdc)
        {
            IntPtr brush = _accentOn ? GetStockObject(BLACK_BRUSH) : _brush;
            if (brush != IntPtr.Zero && GetClientRect(Hwnd, out var client)) FillRect(hdc, ref client, brush);
        }

        public void Destroy()
        {
            if (IsWindow(Hwnd))
            {
                NativeMethods.SetLayeredWindowAttributes(Hwnd, 0, 0, NativeMethods.LWA_ALPHA);
                NativeMethods.DestroyWindow(Hwnd);
            }
            Release();
        }

        public void Release()
        {
            if (_brush != IntPtr.Zero) DeleteObject(_brush);
            _brush = IntPtr.Zero;
        }

        private bool SetAccent(int state, uint tint)
        {
            var policy = new ACCENT_POLICY
            {
                AccentState   = state,
                AccentFlags   = ACCENT_FLAG_GRADIENT_COLOR,
                GradientColor = tint,
            };
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf<ACCENT_POLICY>());
            try
            {
                Marshal.StructureToPtr(policy, p, false);
                var data = new WINDOWCOMPOSITIONATTRIBDATA
                {
                    Attrib = WCA_ACCENT_POLICY,
                    pvData = p,
                    cbData = Marshal.SizeOf<ACCENT_POLICY>(),
                };
                return SetWindowCompositionAttribute(Hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }
        }
    }

    public static MaximizedScan FindMaximizedApp(IntPtr monitor, NativeMethods.RECT monitorRect, IntPtr focus)
        => MaximizedAppScan.Scan(ZOrder(monitor, monitorRect), focus);

    private static IEnumerable<ZOrderCandidate> ZOrder(IntPtr monitor, NativeMethods.RECT monitorRect)
    {
        for (IntPtr w = GetTopWindow(IntPtr.Zero); w != IntPtr.Zero; w = GetWindow(w, GW_HWNDNEXT))
        {
            if (!IsWindowVisible(w))
            {
                yield return new ZOrderCandidate(w, MaximizedAppScan.NotVisible, false, false, false);
                continue;
            }
            long ex = NativeMethods.GetWindowLongPtr(w, GWL_EXSTYLE).ToInt64();
            string skip =
                (ex & NativeMethods.WS_EX_TOPMOST) != 0 ? MaximizedAppScan.Topmost
                : DwmGetWindowAttribute(w, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0 ? MaximizedAppScan.Cloaked
                : MonitorFromWindow(w, MONITOR_DEFAULTTONEAREST) != monitor ? MaximizedAppScan.OtherMonitor
                : "";
            if (skip.Length > 0)
            {
                yield return new ZOrderCandidate(w, skip, false, false, false);
                continue;
            }
            bool zoomed = IsZoomed(w);
            bool activates = (ex & (NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE)) == 0;
            yield return new ZOrderCandidate(w, "", zoomed, activates, (zoomed || activates) && CoversMonitor(w, monitorRect));
        }
    }

    private static bool CoversMonitor(IntPtr w, NativeMethods.RECT m)
        => DwmGetWindowAttribute(w, DWMWA_EXTENDED_FRAME_BOUNDS, out NativeMethods.RECT r, Marshal.SizeOf<NativeMethods.RECT>()) == 0
           && r.left <= m.left && r.top <= m.top && r.right >= m.right && r.bottom >= m.bottom;

    public static bool ShowsBackdrop(IntPtr app)
    {
        if (DwmGetWindowAttribute(app, DWMWA_SYSTEMBACKDROP_TYPE, out int type, sizeof(int)) != 0) return false;
        if (type is < 2 or > 4) return false;
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        return foreground != IntPtr.Zero && GetAncestor(foreground, GA_ROOTOWNER) == app;
    }

    // Task view and Alt+Tab's switcher share class, styles and size; only the z-order band differs (5 vs 16, undocumented).
    public static IntPtr FindTaskView(IntPtr known)
    {
        if (known != IntPtr.Zero && IsWindow(known) && IsWindowVisible(known)) return known;
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        var text = new System.Text.StringBuilder(64);
        if (foreground == IntPtr.Zero || GetClassName(foreground, text, text.Capacity) == 0
            || text.ToString() != TaskViewClass)
            return IntPtr.Zero;
        try
        {
            return GetWindowBand(foreground, out uint band) && band != ZBID_SYSTEM_TOOLS ? foreground : IntPtr.Zero;
        }
        catch (EntryPointNotFoundException)
        {
            return IntPtr.Zero;
        }
    }

    // Windows 11 app base colour is #202020 dark and #F3F3F3 light (WinUI SolidBackgroundFillColorBase).
    public static uint ThemeBase()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        bool light = key?.GetValue("AppsUseLightTheme") is int v && v != 0;
        return light ? 0x00F3F3F3u : 0x00202020u;
    }
}
