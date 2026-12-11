using Deckle.Audio.Views;
using Deckle.Diagnostics;
using Deckle.Input.PrecisionScroll;
using Deckle.Lighting.Ambient.Views;
using Deckle.Modules;
using Deckle.Shell.TrayMenu;
using Deckle.Transcription.Views;
using Deckle.Localization;

namespace Deckle.App;

internal static class TrayIncidentLines
{
    internal sealed record Source(string IncidentId, string Module, string PageTag);

    internal sealed record Line(string Module, string PageTag);

    internal const string RecordingModule     = "recording";
    internal const string NotificationsModule = "notifications";

    private const string GeneralPageTag = "Deckle.Settings.GeneralPage";

    internal static IReadOnlyList<Source> Sources { get; } =
    [
        new(UserIncidents.PrecisionScroll, ModuleIds.PrecisionScroll,   PrecisionScrollSettingsModule.PageTag),
        new(UserIncidents.Microphone,      RecordingModule,             RecordingSettingsModule.PageTag),
        new(UserIncidents.SpeechModel,     ModuleIds.Transcription,     TranscriptionSettingsModule.PageTag),
        new(UserIncidents.VadModel,        ModuleIds.Transcription,     TranscriptionSettingsModule.PageTag),
        new(UserIncidents.AnytypeBackend,  ModuleIds.Anytype,           GeneralPageTag),
        new(UserIncidents.AnytypeGateway,  ModuleIds.Anytype,           GeneralPageTag),
        new(UserIncidents.HueEvents,       ModuleIds.Ambient,           AmbientSettingsModule.PageTag),
        new(UserIncidents.HuePush,         ModuleIds.Ambient,           AmbientSettingsModule.PageTag),
        new(UserIncidents.ToastsElevated,  NotificationsModule,         GeneralPageTag),
    ];

    internal static IReadOnlyDictionary<string, string> LabelKeys { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ModuleIds.PrecisionScroll] = "TrayMenu_PrecisionScroll",
            [RecordingModule]           = "TrayIncident_Module_Recording",
            [ModuleIds.Transcription]   = "TrayIncident_Module_Transcription",
            [ModuleIds.Ambient]         = "TrayMenu_AmbientLight",
            [NotificationsModule]       = "TrayIncident_Module_Notifications",
        };

    internal const string AnytypeLabel = "Anytype";

    internal static bool HasLabel(string module)
        => module == ModuleIds.Anytype || LabelKeys.ContainsKey(module);

    internal static string LabelOf(string module)
        => module == ModuleIds.Anytype ? AnytypeLabel : Loc.Get(LabelKeys[module]);

    internal static void DeclareAll(UserIncidentRegistry registry)
    {
        foreach (Source source in Sources)
            registry.Declare(source.IncidentId, source.Module, source.PageTag);
    }

    internal static IReadOnlyList<Line> Fold(IReadOnlyList<UserIncident> open)
    {
        var lines = new List<Line>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (UserIncident incident in open)
        {
            if (incident.Module is null || incident.PageTag is null) continue;
            if (seen.Add(incident.Module))
                lines.Add(new Line(incident.Module, incident.PageTag));
        }
        return lines;
    }

    internal static IReadOnlyList<TrayMenuEntry> Compose(
        IReadOnlyList<TrayMenuEntry> lines, IReadOnlyList<TrayMenuEntry> rest)
        => lines.Count == 0 ? rest : [.. lines, new TrayMenuSeparator(), .. rest];
}
