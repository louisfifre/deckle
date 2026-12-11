using System.Runtime.InteropServices;

namespace Deckle.Core;

// WinRT Clipboard.SetContent renders lazily until Flush, unreliable for large payloads; use GlobalAlloc + SetClipboardData

public enum ClipboardWriteStatus
{
    Success,
    AllocFailed,
    OpenFailed,
    SetDataFailed,
    VerifyMissing,
    VerifyLengthMismatch,
}

public readonly record struct ClipboardWriteResult(
    ClipboardWriteStatus Status,
    int ExpectedChars,
    int ActualChars,
    int ByteCount,
    long Handle)
{
    public bool Landed => Status is not (ClipboardWriteStatus.AllocFailed
                                      or ClipboardWriteStatus.OpenFailed
                                      or ClipboardWriteStatus.SetDataFailed);
}

public interface IClipboardWriter
{
    ClipboardWriteResult TryWriteText(string text);
}

public sealed class Win32ClipboardWriter : IClipboardWriter
{
    public static Win32ClipboardWriter Instance { get; } = new();

    private Win32ClipboardWriter() { }

    public ClipboardWriteResult TryWriteText(string text) =>
        Win32Clipboard.TryCopyText(text);
}

public static class Win32Clipboard
{
    private const uint GMEM_MOVEABLE  = 0x0002;
    private const uint CF_UNICODETEXT = 13;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);
    [DllImport("user32.dll")]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll")]
    private static extern bool EmptyClipboard();
    [DllImport("user32.dll")]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);
    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardData(uint uFormat);
    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    public static ClipboardWriteResult TryCopyText(string text)
    {
        int expected  = text.Length;
        int byteCount = (expected + 1) * 2;

        IntPtr hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)byteCount);
        if (hMem == IntPtr.Zero)
            return new ClipboardWriteResult(ClipboardWriteStatus.AllocFailed, expected, -1, byteCount, 0);

        IntPtr ptr = GlobalLock(hMem);
        if (ptr == IntPtr.Zero)
            return new ClipboardWriteResult(ClipboardWriteStatus.AllocFailed, expected, -1, byteCount, (long)hMem);

        Marshal.Copy(text.ToCharArray(), 0, ptr, expected);
        Marshal.WriteInt16(ptr, expected * 2, 0);
        GlobalUnlock(hMem);

        if (!OpenClipboard(IntPtr.Zero))
            return new ClipboardWriteResult(ClipboardWriteStatus.OpenFailed, expected, -1, byteCount, (long)hMem);

        EmptyClipboard();
        IntPtr setHandle = SetClipboardData(CF_UNICODETEXT, hMem);
        CloseClipboard();
        if (setHandle == IntPtr.Zero)
            return new ClipboardWriteResult(ClipboardWriteStatus.SetDataFailed, expected, -1, byteCount, (long)hMem);

        ClipboardWriteStatus status = ClipboardWriteStatus.Success;
        int actual = -1;
        if (OpenClipboard(IntPtr.Zero))
        {
            IntPtr h = GetClipboardData(CF_UNICODETEXT);
            if (h == IntPtr.Zero)
            {
                status = ClipboardWriteStatus.VerifyMissing;
            }
            else
            {
                IntPtr p = GlobalLock(h);
                string? back = p != IntPtr.Zero ? Marshal.PtrToStringUni(p) : null;
                GlobalUnlock(h);
                actual = back?.Length ?? -1;
                if (back is null || back.Length != expected)
                    status = ClipboardWriteStatus.VerifyLengthMismatch;
            }
            CloseClipboard();
        }

        return new ClipboardWriteResult(status, expected, actual, byteCount, (long)hMem);
    }
}
