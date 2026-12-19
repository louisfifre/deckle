using System.Runtime.InteropServices;

namespace Deckle.Shell.Taskbar;

// System32 dbghelp has no symsrv so it cannot fetch symbols, and it is single-threaded: serialize every call.
internal static partial class DbgHelpNativeMethods
{
    internal const uint SYMOPT_FAIL_CRITICAL_ERRORS = 0x00000200;
    internal const uint SYMOPT_EXACT_SYMBOLS = 0x00000400;

    internal const int SymbolInfoSize = 88;
    internal const int SymbolInfoAddressOffset = 56;
    internal const int SymbolInfoMaxNameLenOffset = 80;

    [LibraryImport("dbghelp.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial uint SymSetOptions(uint options);

    [LibraryImport("dbghelp.dll", EntryPoint = "SymInitializeW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SymInitialize(nint process, string? searchPath, [MarshalAs(UnmanagedType.Bool)] bool invadeProcess);

    [LibraryImport("dbghelp.dll", EntryPoint = "SymLoadModuleExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    internal static partial ulong SymLoadModuleEx(
        nint process, nint file, string imageName, string? moduleName, ulong baseOfDll, uint dllSize, nint data, uint flags);

    [LibraryImport("dbghelp.dll", EntryPoint = "SymFromNameW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SymFromName(nint process, string name, nint symbol);

    [LibraryImport("dbghelp.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SymCleanup(nint process);
}
