using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Deckle.Browser.Views;

// ─── Web apps: what Windows needs to see an app ─────────────────────────────
//
// Two shell artefacts make an installed site an app of its own for Windows:
// its window carries the app's AppUserModelID, so the taskbar gives it a
// button of its own instead of grouping it with Deckle Browser; and its Start
// menu entry, a .lnk running DeckleBrowser.exe --app <address>, carries the
// same ID, so the taskbar matches the window to the entry (its name, its icon,
// and pinning it to the taskbar). Both go through the shell's property store
// (IPropertyStore), the one way Windows offers for either.
internal static class WebAppShell
{
    // PKEY_AppUserModel_ID.
    private static readonly PropertyKey AppUserModelIdKey = new(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);

    private const ushort VT_EMPTY = 0;
    private const ushort VT_LPWSTR = 31;

    /// <summary>Gives a window the app's identity in the taskbar; null clears it,
    /// as Windows asks before the window goes.</summary>
    public static void SetWindowAppId(IntPtr hwnd, string? appUserModelId)
    {
        Guid iid = typeof(IPropertyStore).GUID;
        Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(hwnd, ref iid, out IPropertyStore store));
        try
        {
            SetString(store, AppUserModelIdKey, appUserModelId);
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    /// <summary>The identity the taskbar reads on a window; null when it has none.</summary>
    public static string? GetWindowAppId(IntPtr hwnd)
    {
        Guid iid = typeof(IPropertyStore).GUID;
        Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(hwnd, ref iid, out IPropertyStore store));
        try
        {
            PropertyKey key = AppUserModelIdKey;
            Marshal.ThrowExceptionForHR(store.GetValue(ref key, out PropVariant value));
            try
            {
                return value.Type == VT_LPWSTR ? Marshal.PtrToStringUni(value.Pointer) : null;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    /// <summary>Writes the .lnk: the target, its arguments, its icon and the app's identity.</summary>
    public static void WriteShortcut(string lnkPath, string targetExe, string arguments, string? iconPath, string appUserModelId)
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(targetExe);
            link.SetArguments(arguments);
            link.SetWorkingDirectory(Path.GetDirectoryName(targetExe)!);
            link.SetIconLocation(iconPath ?? targetExe, 0);

            var store = (IPropertyStore)link;
            SetString(store, AppUserModelIdKey, appUserModelId);
            Marshal.ThrowExceptionForHR(store.Commit());

            ((IPersistFile)link).Save(lnkPath, true);
        }
        finally
        {
            Marshal.ReleaseComObject(link);
        }
    }

    public static (string Target, string Arguments)? ReadShortcut(string lnkPath)
    {
        const int Capacity = 4096;
        IntPtr path = Marshal.AllocHGlobal(Capacity * sizeof(char));
        IntPtr arguments = Marshal.AllocHGlobal(Capacity * sizeof(char));
        var link = (IShellLinkW)new ShellLink();
        try
        {
            Marshal.WriteInt16(path, 0);
            Marshal.WriteInt16(arguments, 0);
            ((IPersistFile)link).Load(lnkPath, 0);
            link.GetPath(path, Capacity, IntPtr.Zero, 0);
            link.GetArguments(arguments, Capacity);
            return (Marshal.PtrToStringUni(path) ?? "", Marshal.PtrToStringUni(arguments) ?? "");
        }
        catch (Exception ex) when (ex is COMException or IOException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(link);
            Marshal.FreeHGlobal(path);
            Marshal.FreeHGlobal(arguments);
        }
    }

    private static void SetString(IPropertyStore store, PropertyKey key, string? value)
    {
        var variant = new PropVariant { Type = value is null ? VT_EMPTY : VT_LPWSTR };
        variant.Pointer = value is null ? IntPtr.Zero : Marshal.StringToCoTaskMemUni(value);
        try
        {
            Marshal.ThrowExceptionForHR(store.SetValue(ref key, ref variant));
        }
        finally
        {
            if (variant.Pointer != IntPtr.Zero) Marshal.FreeCoTaskMem(variant.Pointer);
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct PropertyKey(Guid formatId, uint propertyId)
    {
        public readonly Guid FormatId = formatId;
        public readonly uint PropertyId = propertyId;
    }

    // PROPVARIANT: the type, three reserved words, then the value; 24 bytes on x64.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    // Every method in vtable order; the ones not called keep their slot.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath(IntPtr file, int size, IntPtr data, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription(IntPtr name, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory(IntPtr dir, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments(IntPtr args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out ushort hotkey);
        void SetHotkey(ushort hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation(IntPtr iconPath, int size, out int icon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int icon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
