namespace Deckle.Diagnostics;

public static class UserIncidents
{
    public const string PrecisionScroll = "precision_scroll";

    public const string Microphone = "microphone";

    public const string SpeechModel = "speech_model";

    public const string VadModel = "vad_model";

    public const string AnytypeBackend = "anytype_backend";

    public const string AnytypeGateway = "anytype_gateway";

    public const string HuePush = "hue_push";

    public const string HueEvents = "hue_events";

    // Windows does not show notifications from a process running as administrator
    public const string ToastsElevated = "toasts_elevated";

    public static IReadOnlyList<string> All { get; } =
    [
        PrecisionScroll, Microphone, SpeechModel, VadModel,
        AnytypeBackend, AnytypeGateway, HuePush, HueEvents, ToastsElevated,
    ];
}
