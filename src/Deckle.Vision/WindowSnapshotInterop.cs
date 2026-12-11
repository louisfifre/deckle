using System.Runtime.InteropServices;
using System.Text;
using Windows.Graphics.Capture;
using WinRT;

namespace Deckle.Vision;

internal static class WindowSnapshotInterop
{
    // No managed GraphicsCaptureItem ctor for an HWND: call IGraphicsCaptureItemInterop.CreateForWindow by vtable, not [ComImport].

    private static readonly Guid IID_IGraphicsCaptureItemInterop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid IID_IGraphicsCaptureItem = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");

    [DllImport("combase.dll", PreserveSig = false, ExactSpelling = true)]
    private static extern void RoGetActivationFactory(nint activatableClassId, in Guid iid, out nint factory);

    [DllImport("combase.dll", PreserveSig = false, ExactSpelling = true)]
    private static extern void WindowsCreateString(
        [MarshalAs(UnmanagedType.LPWStr)] string sourceString, int length, out nint hstring);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int WindowsDeleteString(nint hstring);

    public static GraphicsCaptureItem CreateItemForWindow(nint hwnd)
    {
        const string className = "Windows.Graphics.Capture.GraphicsCaptureItem";
        WindowsCreateString(className, className.Length, out nint classId);
        try
        {
            RoGetActivationFactory(classId, in IID_IGraphicsCaptureItemInterop, out nint interop);
            try
            {
                unsafe
                {
                    // vtable: IUnknown (3 slots), then CreateForWindow (slot 3) and CreateForMonitor (slot 4).
                    var vtbl = *(nint**)interop;
                    var createForWindow = (delegate* unmanaged<nint, nint, Guid*, nint*, int>)vtbl[3];
                    Guid iid = IID_IGraphicsCaptureItem;
                    nint itemPtr;
                    Marshal.ThrowExceptionForHR(createForWindow(interop, hwnd, &iid, &itemPtr));
                    try
                    {
                        return MarshalInspectable<GraphicsCaptureItem>.FromAbi(itemPtr);
                    }
                    finally
                    {
                        Marshal.Release(itemPtr);
                    }
                }
            }
            finally
            {
                Marshal.Release(interop);
            }
        }
        finally
        {
            WindowsDeleteString(classId);
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowText(nint hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    private const int DWMWA_CLOAKED = 14;

    public static string GetTitle(nint hwnd)
    {
        var text = new StringBuilder(256);
        GetWindowText(hwnd, text, text.Capacity);
        return text.ToString();
    }

    public static bool IsCloaked(nint hwnd)
        => DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    public static IReadOnlyList<nint> VisibleWindowsOfThisProcess()
    {
        uint self = (uint)Environment.ProcessId;
        var found = new List<nint>();
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == self && IsWindowVisible(hwnd) && !IsIconic(hwnd) && !IsCloaked(hwnd))
                found.Add(hwnd);
            return true;
        }, 0);
        return found;
    }
}
