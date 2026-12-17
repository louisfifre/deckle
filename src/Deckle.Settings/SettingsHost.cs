using Microsoft.UI.Xaml;

namespace Deckle.Settings;

public static class SettingsHost
{
    public static Action<string>? ApplyTheme;

    public static Action<string?>? RestartApp;

    public static Func<Window?>? GetSettingsWindow;

    public static Action? OpenSetupWizard;

    public static Func<bool>? IsSpeechProvisioned;

    public static Func<string, ParakeetModelFolderState>? InspectParakeetModelFolder;

    public static Func<string>? GetAppVersion;
    public static Func<string>? GetAppStage;
    public static Func<string?>? GetAvailableUpdateVersion;
    public static Action? StartUpdate;

    public static Action<string>? RelocateDataRoot;

    public static Func<string, bool>? IsHotkeyActionAvailable;

    public static Func<IReadOnlyList<ProfileHotkey>>? ProfileHotkeys;

    public static Func<Task<InterfaceCaptureOutcome?>>? CaptureInterface;
}

public sealed record ParakeetModelFolderState(string Folder, bool IsComplete, bool HasFp16Encoder);

public sealed record ProfileHotkey(string ProfileName, Deckle.Core.HotkeyChord Chord);

public sealed record InterfaceCaptureOutcome(string Folder, int Captured, int Failed);
