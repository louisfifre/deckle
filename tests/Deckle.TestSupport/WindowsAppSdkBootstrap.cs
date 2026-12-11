using Microsoft.Windows.ApplicationModel.DynamicDependency;

namespace Deckle.TestSupport;

// An unpackaged process needs dynamic bootstrap before WinRT activation, or REGDB_E_CLASSNOTREG (0x80040154) occurs.
public static class WindowsAppSdkBootstrap
{
    public static void Initialize()
    {
        Bootstrap.TryInitialize(0x00020005, out _);
    }
}
