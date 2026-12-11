using Deckle.Catalog;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.TrayMenu;
using Deckle.Settings;
using Deckle.Localization;

namespace Deckle.App;

internal sealed record HotkeyAction(
    int Id, string ToggleId, string Label, Func<HotkeyChord?> Chord, Action Invoke);

public partial class App
{
    private const int RecordHotkeyId = 1;

    private static readonly Dictionary<string, (int Id, Func<HotkeysSettings, HotkeyChord?> Chord)> ToggleHotkeys = new()
    {
        ["precision-scroll"] = (2, h => h.PrecisionScroll),
        ["trackpad"]         = (3, h => h.Trackpad),
        ["taskbar-cover"]    = (4, h => h.TaskbarCover),
        ["autocorrect"]      = (5, h => h.Autocorrect),
        ["rewrite"]          = (6, h => h.Rewrite),
        ["ambient"]          = (7, h => h.AmbientLight),
    };

    private IReadOnlyList<HotkeyAction> _hotkeyActions = [];

    private const int FirstProfileHotkeyId = 100;
    private bool _profileHotkeysAvailable;
    private IReadOnlyList<HotkeyAction> _profileHotkeyActions = [];

    private IEnumerable<HotkeyAction> AllHotkeyActions() => _hotkeyActions.Concat(_profileHotkeyActions);

    private IReadOnlyList<HotkeyAction> BuildProfileHotkeyActions()
    {
        if (!_profileHotkeysAvailable) return [];

        var actions = new List<HotkeyAction>();
        List<Llm.Rewrite.RewriteProfile> profiles = Llm.Rewrite.LlmSettingsService.Instance.Current.Profiles;
        for (int i = 0; i < profiles.Count; i++)
        {
            Llm.Rewrite.RewriteProfile profile = profiles[i];
            if (!profile.HasActiveHotkey || profile.Hotkey is not { } chord) continue;
            string profileId = profile.Id;
            actions.Add(new(
                FirstProfileHotkeyId + i,
                "rewrite-profile",
                profile.Name,
                () => chord,
                () => ToggleRecordingFromHotkey(profileId)));
        }
        return actions;
    }

    private bool _hotkeysInstalled;

    private IReadOnlyList<HotkeyAction> BuildHotkeyActions(
        StartupContext context, IReadOnlyList<TrayToggle> toggles)
    {
        var actions = new List<HotkeyAction>();

        if (context.TranscriptionPresent)
        {
            actions.Add(new(
                RecordHotkeyId,
                "record",
                Loc.Get("TrayPanel_Record"),
                () => SettingsService.Instance.Current.Hotkeys.Record,
                ToggleRecordingFromHotkey));
        }

        foreach (TrayToggle toggle in toggles)
        {
            if (!ToggleHotkeys.TryGetValue(toggle.Id, out var hotkey)) continue;
            actions.Add(new(
                hotkey.Id,
                toggle.Id,
                toggle.Label,
                () => hotkey.Chord(SettingsService.Instance.Current.Hotkeys),
                () =>
                {
                    DeckleAppSource.Log.HotkeyToggle();
                    DeckleAppSource.Log.HotkeyToggleDetail(toggle.Id);
                    toggle.Toggle();
                }));
        }

        return actions;
    }

    private IReadOnlyList<GlobalHotkeyBinding> BuildHotkeyBindings()
    {
        var bindings = new List<GlobalHotkeyBinding>();
        foreach (HotkeyAction action in AllHotkeyActions())
        {
            if (action.Chord() is not { IsComplete: true } chord) continue;
            bindings.Add(new(
                action.Id,
                (uint)chord.Modifiers | Core.NativeMethods.MOD_NOREPEAT,
                chord.ScanCode));
        }
        return bindings;
    }

    private string HotkeyChordLabel(int hotkeyId)
        => HotkeyChordText.Format(AllHotkeyActions().FirstOrDefault(a => a.Id == hotkeyId)?.Chord())
           ?? "unbound";

    private void ReportHotkeyFailures(IReadOnlyList<HotkeyRegistrationFailure> failures)
    {
        foreach (HotkeyRegistrationFailure failure in failures)
        {
            HotkeyAction? action = AllHotkeyActions().FirstOrDefault(a => a.Id == failure.Id);
            string label = action?.Label ?? $"id={failure.Id}";
            GlobalHotkeyBinding binding = _hotkeyManager?.Bindings.FirstOrDefault(b => b.Id == failure.Id) ?? default;

            string reason = failure.Win32Error switch
            {
                0    => "key_not_on_layout",
                1409 => "chord_taken",
                _    => "register_failed",
            };
            DeckleAppSource.Log.HotkeyRegistrationFailed(
                action?.ToggleId ?? "unknown", HotkeyChordLabel(failure.Id), reason, failure.Win32Error);
            DeckleAppSource.Log.HotkeyRegistrationFailedDetail(
                action?.ToggleId ?? "unknown", failure.Id, binding.Modifiers, binding.ScanCode, failure.Win32Error);

            string body = failure.Win32Error == 0
                ? Loc.Get("Feedback_HotkeyUnavailable_Body_NotOnLayout")
                : Loc.Get("Feedback_HotkeyUnavailable_Body_Taken");
            DeckleAppSource.Log.UserFeedbackEmitted(
                2,
                Loc.Format("Feedback_HotkeyUnavailable_Title_Format", label),
                body,
                1);
        }
    }

    private void OnShellSettingsChangedForHotkeys()
    {
        _hudWindow?.DispatcherQueue.TryEnqueueOrLog(
            RebindHotkeysIfChanged, "HOTKEY", "hotkey rebind");
    }

    private void RebindHotkeysIfChanged()
    {
        if (_hotkeyManager is null || !_hotkeysInstalled) return;

        _profileHotkeyActions = BuildProfileHotkeyActions();
        IReadOnlyList<GlobalHotkeyBinding> bindings = BuildHotkeyBindings();
        if (bindings.SequenceEqual(_hotkeyManager.Bindings)) return;

        ReportHotkeyFailures(_hotkeyManager.Rebind(bindings));
    }
}
