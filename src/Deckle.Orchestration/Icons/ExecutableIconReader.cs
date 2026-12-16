using System.Runtime.InteropServices;

namespace Deckle.Orchestration;

public static class ExecutableIconReader
{
    public const int IconSize = 32;

    private const int HrFileNotFound = unchecked((int)0x80070002);
    private const int HrPathNotFound = unchecked((int)0x80070003);
    private const int HrAccessDenied = unchecked((int)0x80070005);
    private const int HrInvalidName = unchecked((int)0x8007007B);

    public static ExecutableIcon? TryRead(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

        try
        {
            return ShellIconNativeMethods.GetIcon(path, IconSize);
        }
        catch (COMException ex) when (ex.HResult is HrFileNotFound or HrPathNotFound or HrAccessDenied or HrInvalidName)
        {
            return null;
        }
    }
}
