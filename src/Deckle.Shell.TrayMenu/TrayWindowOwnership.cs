using System;

namespace Deckle.Shell.TrayMenu;

internal static class TrayWindowOwnership
{
    internal const int MaxDepth = 8;

    internal static bool IsOwnedBy(IntPtr window, IntPtr owner, Func<IntPtr, IntPtr> getOwner)
    {
        if (window == IntPtr.Zero || owner == IntPtr.Zero) return false;

        IntPtr current = window;
        for (int depth = 0; depth < MaxDepth; depth++)
        {
            current = getOwner(current);
            if (current == IntPtr.Zero) return false;
            if (current == owner) return true;
        }
        return false;
    }
}
