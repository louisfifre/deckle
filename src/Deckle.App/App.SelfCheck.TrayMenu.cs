using Deckle.Core;
using Deckle.Hosting.SelfCheck;
using Deckle.Shell;
using Deckle.Shell.TrayMenu;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using RECT = Deckle.Core.NativeMethods.RECT;

namespace Deckle.App;

// Where the tray menu lands beside an anchor on the taskbar edge, once the anchor is pushed onto the work area's edge as Windows did on activation, and whether the anchor stays on the icon; on demand only, since it shows a menu on the real desktop and takes the foreground.
public partial class App
{
    private const int TrayMenuOpenings = 20;

    private async Task MeasureTrayMenuAsync(SelfCheckReport report, string outputFolder)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var host = new MessageOnlyHost();
        using var menu = new TrayMenuHost(host.Hwnd, "tray-actions");
        menu.Entries =
        [
            new TrayMenuCommand("first", () => "First", () => { }),
            new TrayMenuCommand("second", () => "Second", () => { }),
            new TrayMenuCommand("third", () => "Third", () => { }),
        ];

        DisplayArea display = DisplayArea.Primary;
        Windows.Graphics.RectInt32 outer = display.OuterBounds;
        Windows.Graphics.RectInt32 work = display.WorkArea;
        int outerRight = outer.X + outer.Width, outerBottom = outer.Y + outer.Height;
        int workRight = work.X + work.Width, workBottom = work.Y + work.Height;
        double s = NativeMethods.GetDpiForWindow(menu.AnchorHwnd) / 96.0;
        int Px(double units) => (int)Math.Round(units * s);

        char side = work.X > outer.X ? 'L'
            : workRight < outerRight ? 'R'
            : work.Y > outer.Y ? 'T'
            : workBottom < outerBottom ? 'B'
            : 'L';
        RECT requested = side switch
        {
            'L' => new RECT { left = outer.X - Px(8), right = outer.X + Px(40), bottom = workBottom - Px(276), top = workBottom - Px(276) - Px(24) },
            'R' => new RECT { left = outerRight - Px(40), right = outerRight + Px(8), bottom = workBottom - Px(276), top = workBottom - Px(276) - Px(24) },
            'T' => new RECT { left = workRight - Px(276) - Px(24), right = workRight - Px(276), top = outer.Y - Px(8), bottom = outer.Y + Px(40) },
            _ => new RECT { left = workRight - Px(276) - Px(24), right = workRight - Px(276), top = outerBottom - Px(40), bottom = outerBottom + Px(8) },
        };
        menu.GetIconRect = () => requested;
        int t = Px(8);

        for (int wait = 0; wait < 50 && menu.AnchorXamlRoot is null; wait++)
            await Task.Delay(100);

        string log = Path.Combine(outputFolder, "tray-menu.txt");
        var misplaced = new List<string>();
        string? png = null;
        int anchorWidth = requested.right - requested.left, anchorHeight = requested.bottom - requested.top;
        (int pushX, int pushY) = side switch
        {
            'L' => (work.X, requested.top),
            'R' => (workRight - anchorWidth, requested.top),
            'T' => (requested.left, work.Y),
            _ => (requested.left, workBottom - anchorHeight),
        };
        for (int i = 1; i <= TrayMenuOpenings; i++)
        {
            ShowWithForeground(menu);
            await Task.Delay(150);
            NativeMethods.SetWindowPos(menu.AnchorHwnd, IntPtr.Zero, pushX, pushY, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
            await Task.Delay(300);
            NativeMethods.GetWindowRect(menu.AnchorHwnd, out RECT anchor);
            RECT? found = FindTrayMenuWindow(menu.AnchorHwnd);
            FrameworkElement? presenter = menu.AnchorXamlRoot is { } root
                ? VisualTreeHelper.GetOpenPopupsForXamlRoot(root).FirstOrDefault()?.Child as FrameworkElement
                : null;
            RECT? visible = found is not null && presenter is not null ? VisibleRect(presenter, anchor) : null;
            bool ok = visible is { } m && SameRect(anchor, requested) && BesideAnchor(side, anchor, m, t);
            string menuText = $"menu_window={(found is { } f ? Box(f) : "not found")} menu_visible={(visible is { } v ? Box(v) : "not found")}";
            if (!ok) misplaced.Add($"#{i} after_move={Box(anchor)} {menuText}");

            if (found is not null && presenter is not null)
            {
                ElementImage.Result image = await ElementImage.CapturePageAsync(presenter, Path.Combine(outputFolder, "tray-menu"));
                png = Path.GetRelativePath(outputFolder, image.Files[0]);
            }

            menu.Hide();
            File.AppendAllLines(log, [$"#{i} requested={Box(requested)} after_move={Box(anchor)} {menuText} ok={(ok ? "true" : "false")}"]);
            await Task.Delay(400);
        }

        int beside = TrayMenuOpenings - misplaced.Count;
        report.Surfaces.Add(new SelfCheckSurface(
            "tray-menu", null, $"{beside}/{TrayMenuOpenings} openings beside the anchor",
            beside == TrayMenuOpenings, clock.ElapsedMilliseconds, png,
            Error: misplaced.Count == 0 ? null : string.Join("; ", misplaced)));
        report.Save(outputFolder);
    }

    private static bool SameRect(RECT a, RECT b)
        => a.left == b.left && a.top == b.top && a.right == b.right && a.bottom == b.bottom;

    private static bool BesideAnchor(char side, RECT a, RECT m, int t)
    {
        bool overlapsVertically = m.top < a.bottom && m.bottom > a.top;
        bool overlapsHorizontally = m.left < a.right && m.right > a.left;
        return side switch
        {
            'L' => a.right - 2 <= m.left && m.left <= a.right + t && overlapsVertically,
            'R' => a.left - t <= m.right && m.right <= a.left + 2 && overlapsVertically,
            'T' => a.bottom - 2 <= m.top && m.top <= a.bottom + t && overlapsHorizontally,
            _ => a.top - t <= m.bottom && m.bottom <= a.top + 2 && overlapsHorizontally,
        };
    }

    private static string Box(RECT r) => $"({r.left},{r.top},{r.right},{r.bottom})";

    // The self-check process does not hold the foreground the shell grants on an icon click; sharing the foreground thread's input state lets SetForegroundWindow succeed.
    private static void ShowWithForeground(TrayMenuHost menu)
    {
        uint current = GetCurrentThreadId();
        uint foreground = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        bool attached = foreground != 0 && foreground != current && AttachThreadInput(current, foreground, true);
        try
        {
            menu.Show();
        }
        finally
        {
            if (attached) AttachThreadInput(current, foreground, false);
        }
    }

    // The menu's popup shares the anchor's XamlRoot, so its offset is relative to the anchor window, not to the popup's own HWND.
    private static RECT VisibleRect(FrameworkElement presenter, RECT anchor)
    {
        Windows.Foundation.Point offset = presenter.TransformToVisual(null).TransformPoint(new Windows.Foundation.Point(0, 0));
        double scale = presenter.XamlRoot.RasterizationScale;
        int left = anchor.left + (int)Math.Round(offset.X * scale);
        int top = anchor.top + (int)Math.Round(offset.Y * scale);
        return new RECT
        {
            left = left,
            top = top,
            right = left + (int)Math.Round(presenter.ActualWidth * scale),
            bottom = top + (int)Math.Round(presenter.ActualHeight * scale),
        };
    }

    private static RECT? FindTrayMenuWindow(IntPtr anchor)
    {
        RECT? best = null;
        long bestArea = -1;
        EnumThreadWindows(GetCurrentThreadId(), (hwnd, _) =>
        {
            if (hwnd == anchor || !NativeMethods.IsWindowVisible(hwnd)) return true;
            IntPtr owner = hwnd;
            for (int depth = 0; depth < 16 && owner != IntPtr.Zero && owner != anchor; depth++)
                owner = NativeMethods.GetWindow(owner, NativeMethods.GW_OWNER);
            if (owner != anchor || !NativeMethods.GetWindowRect(hwnd, out RECT r)) return true;
            long area = (long)(r.right - r.left) * (r.bottom - r.top);
            if (area > bestArea)
            {
                bestArea = area;
                best = r;
            }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    private delegate bool EnumThreadWndProc(IntPtr hwnd, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint threadId, EnumThreadWndProc callback, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint attach, uint attachTo, bool doAttach);
}
