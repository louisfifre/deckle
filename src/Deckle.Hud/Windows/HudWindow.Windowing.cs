using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Shell;

namespace Deckle.Hud;

public sealed partial class HudWindow : Window
{
    public static Func<Windows.Graphics.RectInt32> WorkArea { get; set; } = () => DisplayArea.Primary.WorkArea;

    public Windows.Graphics.RectInt32 GetRectPx()
    {
        var wa = WorkArea();

        uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
        double scale = Dpi.ScaleOf(dpi);

        int w = Dpi.ToPixels(HUD_WIDTH, scale);
        int h = Dpi.ToPixels(HUD_HEIGHT, scale);
        int margin = Dpi.ToPixels(HUD_BOTTOM_MARGIN, scale);

        string position = Settings.SettingsService.Instance.Current.Overlay.Position ?? "";
        int x = wa.X + (wa.Width - w) / 2;
        int y = position.StartsWith("Top")
            ? wa.Y + margin
            : wa.Y + wa.Height - h - margin;

        return new Windows.Graphics.RectInt32(x, y, w, h);
    }

    private void ShowNoActivate()
    {
        bool appearing = !NativeMethods.IsWindowVisible(_hwnd);
        var rect = GetRectPx();
        try
        {
            AppWindow.MoveAndResize(rect);
            WindowingProbe.ReportPlacement("hud", "move_and_resize", ok: true);
        }
        catch (Exception ex)
        {
            WindowingProbe.ReportPlacementFailure("hud", "move_and_resize", ex);
        }

        WindowingProbe.EmitWindowZOrderState(_hwnd, "hud", "before_show_noactivate");
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        WindowingProbe.EmitWindowZOrderState(_hwnd, "hud", "after_show_noactivate");
        bool setposOk = NativeMethods.SetWindowPos(
            _hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOSIZE
            | NativeMethods.SWP_NOMOVE
            | NativeMethods.SWP_NOACTIVATE
            | NativeMethods.SWP_SHOWWINDOW);
        int setposError = setposOk ? 0 : Marshal.GetLastWin32Error();
        WindowingProbe.ReportShow("hud", "setwindowpos_topmost", setposOk, setposError);
        if (appearing)
        {
            ReportTheme();
            SurfacePlacementProbe.Emit("hud", _hwnd, WorkArea());
        }
        _themeCheck.Schedule();
        WindowingProbe.EmitWindowZOrderState(
            _hwnd, "hud", "after_setwindowpos_topmost",
            setposOk, setposError);
        int zOrderProbeGeneration = ++_zOrderProbeGeneration;
        EmitDelayedZOrderState("after_setwindowpos_topmost_50ms", 50, zOrderProbeGeneration, setposOk, setposError);
        EmitDelayedZOrderState("after_setwindowpos_topmost_250ms", 250, zOrderProbeGeneration, setposOk, setposError);

        string position = Settings.SettingsService.Instance.Current.Overlay.Position ?? "";
        string anchor = position.StartsWith("Top") ? "TopCenter" : "BottomCenter";
        WindowingProbe.EmitWindowPositioned(_hwnd, "hud", anchor);
    }

    public void KeepOnTop() => TopmostReassert.Apply(_hwnd, "hud");

    private void EmitDelayedZOrderState(string stage, int delayMs, int generation, bool setposOk, int setposError)
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(delayMs);
        timer.IsRepeating = false;
        timer.Tick += (sender, _) =>
        {
            sender.Stop();
            if (generation != _zOrderProbeGeneration) return;
            WindowingProbe.EmitWindowZOrderState(_hwnd, "hud", stage, setposOk, setposError);
        };
        timer.Start();
    }
}
