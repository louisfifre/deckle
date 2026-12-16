using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Deckle.Core;
using Xunit;

namespace Deckle.Shell.Tests;

public sealed class MessageOnlyHostTests
{
    private const uint WM_NULL = 0x0000;

    [Fact]
    [Trait("Category", "regression")]
    public void TheWindowStillAnswersAfterItsHostObjectIsCollected()
    {
        (IntPtr hwnd, WeakReference host) = CreateAndDropHost();
        try
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.False(host.IsAlive);

            Assert.Equal(IntPtr.Zero, SendMessage(hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero));
        }
        finally
        {
            NativeMethods.DestroyWindow(hwnd);
            NativeMethods.UnregisterClass("WhispMessageHost", NativeMethods.GetModuleHandle(null));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IntPtr, WeakReference) CreateAndDropHost()
    {
        var host = new MessageOnlyHost();
        return (host.Hwnd, new WeakReference(host));
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
