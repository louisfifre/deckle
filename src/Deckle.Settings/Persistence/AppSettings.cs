using Deckle.Core;

namespace Deckle.Settings;

public sealed class AppSettings
{
    public PathsSettings       Paths       { get; set; } = new();
    public AppearanceSettings  Appearance  { get; set; } = new();
    public OverlaySettings     Overlay     { get; set; } = new();
    public UpdatesSettings     Updates     { get; set; } = new();
    public HotkeysSettings     Hotkeys     { get; set; } = new();
    public DeveloperSettings   Developer   { get; set; } = new();
}

public sealed class DeveloperSettings
{
    public bool DeveloperMode { get; set; } = false;
}

public sealed class HotkeysSettings
{
    public HotkeyChord? Record          { get; set; } = new(HotkeyModifiers.Win, 0x29);
    public HotkeyChord? AmbientLight    { get; set; }
    public HotkeyChord? Autocorrect     { get; set; }
    public HotkeyChord? TaskbarCover    { get; set; }
    public HotkeyChord? PrecisionScroll { get; set; }
    public HotkeyChord? Rewrite         { get; set; }
    public HotkeyChord? Trackpad        { get; set; }
}

public sealed class UpdatesSettings
{
    public bool AutoCheckEnabled { get; set; } = true;
}

public sealed class AppearanceSettings
{
    public string Theme { get; set; } = "System";
    public string Animations { get; set; } = "System";
    public bool AnimationsChoiceOffered { get; set; }
}

public sealed class OverlaySettings
{
    public bool Enabled { get; set; } = true;
    public bool FadeOnProximity { get; set; } = true;
    public string Position { get; set; } = "BottomCenter";

    public string TranscriptPanelSide { get; set; } = "Right";
}

public sealed class PathsSettings
{
    public string BackupDirectory { get; set; } = "";
}
