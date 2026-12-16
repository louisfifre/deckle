namespace Deckle.Catalog;

// ─── Glyphs ───────────────────────────────────────────────────────
//
// C# mirror of Icons.xaml (in Deckle.Catalog.Themes), for code that sets
// FontIcon.Glyph.
// Any key added here must be added to Icons.xaml too, and vice versa:
// the two are kept in sync by hand.
//
// Nested static classes mirror the dotted XAML keys
// (Icon.Badge.Success → Glyphs.Badge.Success).
//
// Constants hold the Fluent Icons character itself, which renders as a
// box in editors without the font; Icons.xaml shows the hex code.

public static class Glyphs
{
    // Navigation / Section headers
    // Segoe Fluent "Setting" (E713) — the General node of the rail.
    public const string Settings = "";
    public const string Home = "";
    public const string Microphone = "";
    public const string Speech = "";
    public const string Sparkle = "";
    public const string Lightbulb = "";
    public const string Trackpad = "";
    public const string Mouse = "";
    public const string Diagnostics = "";
    public const string Logs = "";

    // Segoe Fluent "Spelling" (F87B) — proofing / autocorrect.
    public const string Autocorrect = "";

    // Segoe Fluent "Dictionary" (E82D) — the Lexicon page.
    public const string Lexicon = "";

    // Segoe Fluent "DockBottom" (E90E) — the taskbar cover.
    public const string Taskbar = "";

    // Segoe Fluent "Game" (E7FC) — the apps and games registry.
    public const string Games = "";

    // Common semantic concepts
    public const string Shortcut = "";
    public const string Theme = "";
    public const string Overlay = "";
    public const string Model = "";
    public const string Paste = "";
    public const string Launch = "";
    public const string Lightning = "";
    public const string Setup = "";
    public const string Folder = "";
    // Segoe Fluent "OpenLocal" (E8DA): the icon-only button that opens the folder picker.
    public const string Speaker = "";
    public const string Latency = "";

    // Common actions
    public const string Reset = "";
    public const string Search = "";
    public const string Copy = "";
    public const string Save = "";
    public const string Delete = "";
    public const string Export = "";
    public const string Close = "";
    public const string Download = "";
    public const string Refresh = "";
    public const string OpenExternal = "";
    public const string Cancel = "";
    // Segoe Fluent "ChevronRight" (E76C): a link that opens something beside.
    public const string ChevronRight = "";

    // Transcription specifics
    public const string Tokens = "";
    public const string Tuning = "";

    // Diagnostics specifics
    public const string AppLog = "";
    public const string AudioRecording = "";
    public const string VoiceLevel = "";

    public const string Window = "";
    // Segoe Fluent "View" (E890), the eye: the tile that opens a live preview.
    public const string Preview = "";

    // Ambient / Hue specifics
    public const string Bridge = "";
    public const string Endpoint = "";
    public const string Link = "";
    public const string List = "";

    public static class Transport
    {
        public const string Pause = "";
        public const string Play = "\uE768";
        public const string Previous = "\uE892";
        public const string Next = "\uE893";
    }

    public static class Badge
    {
        public const string Success = "";
        public const string Critical = "";
        public const string Warning = "";
        public const string Info = "";
    }

    // The Browser panel's button row (Icons.xaml, Browser cluster).
    public static class Browser
    {
        public const string Back = "";
        public const string Forward = "";
        public const string Pane = "";
        // Segoe Fluent "FullScreen" (E740), the full-screen button.
        public const string FullScreen = "";
        // Segoe Fluent "Camera" (E722), the capture button.
        public const string Capture = "";
        // The site settings button.
        public const string SiteSettings = "\uE72E";
        // The blocker's state shield.
        public const string Shield = "\uEA18";
        // A page without its own icon.
        public const string Globe = "\uE774";
        // The speaker: a tab playing sound, the mute button.
        public const string Volume = "\uE767";
        // The speaker crossed out: the muted state.
        public const string Mute = "\uE74F";
        // The plus: a new tab.
        public const string NewTab = "\uE710";
        // Picture in picture.
        public const string PictureInPicture = "\uEE49";
        // The downloads button.
        public const string Downloads = "\uE896";
        // Chevron up: previous match.
        public const string FindPrevious = "\uE70E";
        // Chevron down: next match.
        public const string FindNext = "\uE70D";
        public const string Camera = "\uE722";
        public const string Microphone = "\uE720";
        public const string Location = "\uE81D";
        public const string Notifications = "\uEA8F";
        public const string Clipboard = "\uE77F";
    }

    // The Mail window (Icons.xaml, Mail cluster). Written as escapes: the
    // code points are listed there with their names.
    public static class Mail
    {
        public const string Activity = "\uE81C";
        public const string Attachment = "\uE723";
        public const string Undo = "\uE7A7";
        public const string Rename = "\uE70F";
        public const string Open = "\uE76C";
        public const string Problems = "\uE783";
        public const string Add = "\uE710";
        public const string File = "\uE8A5";
    }
}
