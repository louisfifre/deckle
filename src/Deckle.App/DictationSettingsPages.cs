using Deckle.Catalog;

namespace Deckle.App;

internal static class DictationSettingsPages
{
    internal const int GeneralOrder = 100;
    internal const int MicrophoneOrder = 105;

    internal static void Register(
        Action<SettingsModuleDescriptor, IReadOnlyList<SettingSearchEntry>> register)
    {
        register(
            Transcription.Views.TranscriptionSettingsModule.Describe(GeneralOrder),
            Transcription.Views.SettingsSearch.Entries);
        register(
            Audio.Views.RecordingSettingsModule.Describe(MicrophoneOrder),
            Audio.Views.SettingsSearch.Entries);
    }
}
