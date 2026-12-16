using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Input;

namespace Deckle.Shell.Taskbar;

public sealed class WindowsKeyInjector : IWindowsKeyInjector
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;

    private const ushort VkLeftWindows = 0x5B;
    private const ushort VkT = 0x54;
    private const ushort VkThrowaway = 0xFF;

    private static readonly int InputSize = Marshal.SizeOf<INPUT>();

    public int LastWin32Error { get; private set; }

    public bool SuppressStart() => Send(
    [
        Key(VkThrowaway, 0),
        Key(VkThrowaway, KeyEventKeyUp),
    ]);

    public bool FocusTaskbar() => Send(
    [
        Key(VkLeftWindows, KeyEventExtendedKey),
        Key(VkT, 0),
        Key(VkT, KeyEventKeyUp),
        Key(VkLeftWindows, KeyEventExtendedKey | KeyEventKeyUp),
    ]);

    private static INPUT Key(ushort virtualKey, uint flags) => new()
    {
        type = InputKeyboard,
        ki_wVk = virtualKey,
        ki_dwFlags = flags,
        ki_dwExtraInfo = SendInputInterop.InjectionTag,
    };

    private bool Send(INPUT[] inputs)
    {
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, InputSize);
        LastWin32Error = sent == inputs.Length ? 0 : Marshal.GetLastPInvokeError();
        return sent == inputs.Length;
    }
}
