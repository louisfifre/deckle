using System.Runtime.InteropServices;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public static partial class ClickSetting
{
    private const uint SSF_DOUBLECLICKINWEBVIEW = 0x80;

    private const uint DoubleClickBit = 1u << 5;

    [StructLayout(LayoutKind.Sequential)]
    private struct ShellState
    {
        public uint Flags;
        public uint Unused1, Unused2, Unused3, Unused4, Unused5, Unused6, Flags2;
    }

    [LibraryImport("shell32.dll")]
    private static partial void SHGetSetSettings(ref ShellState state, uint mask, [MarshalAs(UnmanagedType.Bool)] bool set);

    private static int _failureLogged;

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
                DeckleFoldersSource.Log.ClickSettingUnreadable(ExceptionTypeName.Of(ex), ex.HResult);
            return false;
        }
    }
}
