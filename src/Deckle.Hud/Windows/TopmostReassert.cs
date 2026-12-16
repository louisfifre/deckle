using System.Diagnostics;
using System.Text;
using Deckle.Core;

namespace Deckle.Hud;

// Puts a visible HUD surface back on top only when a non-topmost window sits
// above it; TopmostGuard calls it.
internal static class TopmostReassert
{
    internal static void Apply(IntPtr hwnd, string surface)
    {
        if (!NativeMethods.IsWindowVisible(hwnd)) return;
        IntPtr intruder = TopmostIntrusion.FindIntruder(WindowsAbove(hwnd));
        if (intruder == IntPtr.Zero) return;
        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOACTIVATE);
        DeckleHudSource.Log.SurfaceCoveredRepaired(surface, ProcessName(intruder), ClassName(intruder));
    }

    private static IEnumerable<WindowAbove> WindowsAbove(IntPtr hwnd)
    {
        for (IntPtr above = NativeMethods.GetWindow(hwnd, NativeMethods.GW_HWNDPREV);
             above != IntPtr.Zero;
             above = NativeMethods.GetWindow(above, NativeMethods.GW_HWNDPREV))
            yield return new WindowAbove(above, IsTopmost(above));
    }

    internal static bool IsTopmost(IntPtr hwnd)
        => ((long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOPMOST) != 0;

    private static string ProcessName(IntPtr hwnd)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return "";
        }
    }

    private static string ClassName(IntPtr hwnd)
    {
        var name = new StringBuilder(256);
        NativeMethods.GetClassName(hwnd, name, name.Capacity);
        return name.ToString();
    }
}
