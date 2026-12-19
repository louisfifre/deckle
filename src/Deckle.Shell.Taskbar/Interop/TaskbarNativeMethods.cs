using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Deckle.Shell.Taskbar;

internal static partial class TaskbarNativeMethods
{
    internal const uint REG_NOTIFY_CHANGE_NAME = 0x00000001;

    internal const uint REG_NOTIFY_CHANGE_LAST_SET = 0x00000004;

    internal const int ERROR_SUCCESS = 0;

    // RegNotifyChangeKeyValue signals once and must be re-armed; its registration lives with the calling thread.
    [LibraryImport("advapi32.dll")]
    internal static partial int RegNotifyChangeKeyValue(
        SafeRegistryHandle hKey,
        [MarshalAs(UnmanagedType.Bool)] bool bWatchSubtree,
        uint dwNotifyFilter,
        SafeWaitHandle hEvent,
        [MarshalAs(UnmanagedType.Bool)] bool fAsynchronous);
}
