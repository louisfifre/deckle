using System.Diagnostics;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using static Deckle.Contributions.DeckleContributionsSource;

namespace Deckle.Contributions;

public sealed partial class ContributionHost
{
    public IEnumerable<Window> OpenWindows =>
        _slots.Values.Select(s => s.Open).OfType<Window>().ToList();

    public IReadOnlyList<KeyValuePair<string, Window>> OpenNamedWindows =>
        _slots.Where(s => s.Value.Open is not null)
            .Select(s => new KeyValuePair<string, Window>(s.Key, s.Value.Open!))
            .ToList();

    public IReadOnlyList<Window> DeveloperOnlyOpenWindows =>
        _slots.Values.Where(s => s.Definition.DeveloperOnly).Select(s => s.Open).OfType<Window>().ToList();

    public bool IsOpen(string windowName) =>
        _slots.TryGetValue(windowName, out WindowSlot? slot) && slot.Open is not null;

    public bool Open(string windowName)
    {
        string? refusal = Refusal(windowName);
        if (refusal is not null)
        {
            Log.WindowNotOpened(windowName, refusal);
            return false;
        }

        WindowSlot slot = _slots[windowName];
        Window window = Ensure(windowName);
        slot.Definition.Show(window);
        _services.WindowOpened(windowName);
        return true;
    }

    public Window Ensure(string windowName)
    {
        if (!_slots.TryGetValue(windowName, out WindowSlot? slot))
            throw new ArgumentException($"No contributed window is named '{windowName}'.", nameof(windowName));
        if (slot.Open is not null) return slot.Open;

        var sw = Stopwatch.StartNew();
        Window window = _services.CreateOrLog(windowName, slot.Definition.Create);
        _services.Place(window, windowName);
        _services.WhenClosed(window, () =>
        {
            if (ReferenceEquals(slot.Open, window)) slot.Open = null;
            slot.Definition.OnClosed?.Invoke(window);
        });

        slot.Open = window;
        slot.Definition.SetRecordingState?.Invoke(window, _lastRecordingState);
        _services.ApplyTheme(window);
        DeckleWindowingSource.Log.WindowLoadComplete(windowName, sw.ElapsedMilliseconds);
        return window;
    }

    public void SetRecordingState(bool isRecording)
    {
        _lastRecordingState = isRecording;
        foreach (WindowSlot slot in _slots.Values)
        {
            if (slot.Open is { } window) slot.Definition.SetRecordingState?.Invoke(window, isRecording);
        }
    }

    private string? Refusal(string windowName)
    {
        if (!_slots.TryGetValue(windowName, out WindowSlot? slot)) return WindowRefusals.UnknownWindow;
        if (slot.Definition.DeveloperOnly && !_services.DeveloperModeEnabled)
            return WindowRefusals.DeveloperModeOff;
        if (slot.Owner.Descriptor is { } module && !_services.IsModulePresent(module.Id))
            return WindowRefusals.ModuleAbsent;
        return null;
    }
}
