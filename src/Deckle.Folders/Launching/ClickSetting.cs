using System.Runtime.InteropServices;

namespace Deckle.Folders;

// Windows' choice of click to open an item: File Explorer options > General >
// "Click items as follows". Read through SHGetSetSettings with
// SSF_DOUBLECLICKINWEBVIEW, whose SHELLSTATE bit fDoubleClickInWebView is set
// for "Double-click to open an item" and clear for "Single-click to open an
// item (point to select)" (Microsoft Learn, SHELLSTATE).
//
// The file tool, the map's rows and the sizes' rows follow it (spec, "Moving
// among folders" 7 and 8). The photo gallery and the folder pane keep their
// own gestures: a click there selects or expands, whatever Windows is set to.
public static partial class ClickSetting
{
    private const uint SSF_DOUBLECLICKINWEBVIEW = 0x80;

    // The first DWORD of SHELLSTATE holds the bit fields; fDoubleClickInWebView
    // is its sixth (fShowAllObjects, fShowExtensions, fNoConfirmRecycle,
    // fShowSysFiles, fShowCompColor, then it).
    private const uint DoubleClickBit = 1u << 5;

    // SHELLSTATE is 32 bytes: eight DWORDs, the shell fills what the mask asks.
    [StructLayout(LayoutKind.Sequential)]
    private struct ShellState
    {
        public uint Flags;
        public uint Unused1, Unused2, Unused3, Unused4, Unused5, Unused6, Flags2;
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHGetSetSettings(ref ShellState state, uint mask, [MarshalAs(UnmanagedType.Bool)] bool set);

    private static int _failureLogged;

    // True when Windows is set to open with one click. Read at each click, the
    // call being cheap, so a change in Windows applies at once. On any failure
    // the answer is Windows' default, the double-click, and the failure is
    // logged once, not at every click.
    public static bool IsSingleClick()
    {
        try
        {
            var state = new ShellState();
            SHGetSetSettings(ref state, SSF_DOUBLECLICKINWEBVIEW, false);
            return (state.Flags & DoubleClickBit) == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or SEHException)
        {
            if (Interlocked.Exchange(ref _failureLogged, 1) == 0)
                DeckleFoldersSource.Log.ClickSettingUnreadable(ex.GetType().Name, ex.HResult);
            return false;
        }
    }
}
