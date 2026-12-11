using System.Runtime.InteropServices;
using Microsoft.Win32;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[Trait("Category", "regression")]
public sealed class CompositionDiagGuardTests : IDisposable
{
    private const string DebugKey = @"Software\Microsoft\XAML\Debug";
    private const string ValueName = "DisableCompositionDiag";
    private const int Absent = -1;

    private delegate int ReadSwitchFn(int guarded);

    private readonly nint _library;
    private readonly ReadSwitchFn? _read;

    public CompositionDiagGuardTests()
    {
        string path = Path.Combine(AppContext.BaseDirectory, VersionedNativeCopy.DllName);
        if (!File.Exists(path)) return;
        _library = NativeLibrary.Load(path);
        _read = Marshal.GetDelegateForFunctionPointer<ReadSwitchFn>(
            NativeLibrary.GetExport(_library, "DeckleTaskbarReadCompositionDiagSwitch"));
    }

    public void Dispose()
    {
        if (_library != 0) NativeLibrary.Free(_library);
    }

    [Fact]
    public void TheAdvisingThreadReadsTheCompositionDiagnosticsAsDisabled()
    {
        if (_read is null) return;
        Assert.Equal(1, _read(1));
    }

    [Fact]
    public void EveryOtherReadSeesTheRegistryAsItIs()
    {
        if (_read is null) return;
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(DebugKey);
        int expected = key?.GetValue(ValueName) is int value ? value : Absent;
        Assert.Equal(expected, _read(0));
    }
}
