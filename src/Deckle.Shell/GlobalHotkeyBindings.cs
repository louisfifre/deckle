using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell;

public readonly record struct GlobalHotkeyBinding(int Id, uint Modifiers, uint ScanCode);

// RegisterHotKey fails with 1409 (ERROR_HOTKEY_ALREADY_REGISTERED) when another app or binding owns the chord.
public sealed record HotkeyRegistrationFailure(int Id, int Win32Error);

internal interface IGlobalHotkeyApi
{
    bool Register(IntPtr window, int id, uint modifiers, uint virtualKey);
    bool Unregister(IntPtr window, int id);
    int LastError { get; }
}

internal sealed class GlobalHotkeyBindings(
    IntPtr window, IGlobalHotkeyApi api, Action<int, bool, int>? onRelease = null)
{
    private readonly List<int> _acquired = [];
    private readonly Dictionary<int, int> _releaseErrors = [];

    public IReadOnlyList<HotkeyRegistrationFailure> Register(
        IReadOnlyList<GlobalHotkeyBinding> requested,
        Func<uint, uint> resolveVirtualKey)
    {
        Unregister();

        var failures = new List<HotkeyRegistrationFailure>();
        foreach (GlobalHotkeyBinding binding in requested)
        {
            if (_acquired.Contains(binding.Id))
            {
                failures.Add(new(binding.Id, _releaseErrors.GetValueOrDefault(binding.Id)));
                continue;
            }

            uint virtualKey = resolveVirtualKey(binding.ScanCode);
            if (virtualKey == 0)
            {
                failures.Add(new(binding.Id, 0));
                continue;
            }

            if (api.Register(window, binding.Id, binding.Modifiers, virtualKey))
                _acquired.Add(binding.Id);
            else
                failures.Add(new(binding.Id, api.LastError));
        }
        return failures;
    }

    public bool Unregister()
    {
        for (int index = _acquired.Count - 1; index >= 0; index--)
        {
            int id = _acquired[index];
            if (api.Unregister(window, id))
            {
                _acquired.RemoveAt(index);
                _releaseErrors.Remove(id);
                onRelease?.Invoke(id, true, 0);
            }
            else
            {
                int error = api.LastError;
                _releaseErrors[id] = error;
                onRelease?.Invoke(id, false, error);
            }
        }
        return _acquired.Count == 0;
    }
}

internal sealed class Win32GlobalHotkeyApi : IGlobalHotkeyApi
{
    public bool Register(IntPtr window, int id, uint modifiers, uint virtualKey) =>
        NativeMethods.RegisterHotKey(window, id, modifiers, virtualKey);

    public bool Unregister(IntPtr window, int id) =>
        NativeMethods.UnregisterHotKey(window, id);

    public int LastError => Marshal.GetLastWin32Error();
}
