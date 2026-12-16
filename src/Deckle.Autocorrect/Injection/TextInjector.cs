using System.Runtime.InteropServices;
using Deckle.Core;
using Deckle.Input;

namespace Deckle.Autocorrect;

public sealed class TextInjector : ITextInjector
{
    private const uint INPUT_KEYBOARD = 1;

    private const uint KEYEVENTF_KEYUP   = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    private const ushort VK_BACK = 0x08;

    private static readonly int InputSize = Marshal.SizeOf<INPUT>();

    public int LastWin32Error { get; private set; }

    public bool Replace(string current, string target)
    {
        var plan = InjectionPlan.Compute(current, target);
        if (plan.IsNoOp) return true;

        var inputs = new INPUT[(plan.Backspaces + plan.Text.Length) * 2];
        int i = 0;

        for (int b = 0; b < plan.Backspaces; b++)
        {
            inputs[i++] = KeyEvent(VK_BACK, 0, 0);
            inputs[i++] = KeyEvent(VK_BACK, 0, KEYEVENTF_KEYUP);
        }

        foreach (char unit in plan.Text)
        {
            inputs[i++] = KeyEvent(0, unit, KEYEVENTF_UNICODE);
            inputs[i++] = KeyEvent(0, unit, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP);
        }

        return Send(inputs);
    }

    public bool TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return true;

        var inputs = new INPUT[text.Length * 2];
        int i = 0;
        foreach (char unit in text)
        {
            inputs[i++] = KeyEvent(0, unit, KEYEVENTF_UNICODE);
            inputs[i++] = KeyEvent(0, unit, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP);
        }

        return Send(inputs);
    }

    public bool ReplaceClosedParagraph(string original, string replacement)
    {
        var keys = ParagraphReplacementPlan.Compute(original, replacement);
        var inputs = new INPUT[keys.Count];
        for (int i = 0; i < inputs.Length; i++)
        {
            var key = keys[i];
            uint flags = (key.IsUnicode ? KEYEVENTF_UNICODE : 0) | (key.Release ? KEYEVENTF_KEYUP : 0);
            inputs[i] = KeyEvent(key.VirtualKey, key.Unit, flags);
        }
        return Send(inputs);
    }

    private static INPUT KeyEvent(ushort vk, ushort scan, uint flags) => new()
    {
        type           = INPUT_KEYBOARD,
        ki_wVk         = vk,
        ki_wScan       = scan,
        ki_dwFlags     = flags,
        ki_dwExtraInfo = SendInputInterop.InjectionTag,
    };

    private bool Send(INPUT[] inputs)
    {
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, InputSize);
        LastWin32Error = sent == inputs.Length ? 0 : Marshal.GetLastPInvokeError();
        return sent == inputs.Length;
    }
}
