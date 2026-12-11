using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Catalog;
using Deckle.Diagnostics.Telemetry;

namespace Deckle.Transcription.Views;

public sealed partial class TranscriptionTelemetryViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial bool TelemetryCorpusEnabled { get; set; }

    [ObservableProperty]
    public partial bool RecordAudioCorpus { get; set; }

    [ObservableProperty]
    public partial int AudioCorpusContentIndex { get; set; }

    public TranscriptionTelemetryViewModel()
    {
        _isSyncing = true;
        TelemetryCorpusEnabled = false;
        RecordAudioCorpus = false;
        AudioCorpusContentIndex = 0;
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var t = TelemetrySettingsService.Instance.Current;
            TelemetryCorpusEnabled = t.CorpusEnabled;
            RecordAudioCorpus = t.RecordAudioCorpus;
            AudioCorpusContentIndex = (int)t.AudioCorpusContent;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    partial void OnTelemetryCorpusEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        Push();
    }

    partial void OnRecordAudioCorpusChanged(bool value)
    {
        if (_isSyncing) return;
        Push();
    }

    partial void OnAudioCorpusContentIndexChanged(int value)
    {
        if (_isSyncing || value < 0) return;
        Push();
    }

    private void Push()
    {
        var t = TelemetrySettingsService.Instance.Current;
        t.CorpusEnabled = TelemetryCorpusEnabled;
        t.RecordAudioCorpus = RecordAudioCorpus;
        t.AudioCorpusContent = AudioCorpusContentIndex < 0
            ? AudioCorpusContent.MatchTranscription
            : (AudioCorpusContent)AudioCorpusContentIndex;
        TelemetrySettingsService.Instance.Save();
    }

    public IReadOnlyList<SettingDescriptor> Settings =>
    [
        Setting.Group("GeneralCorpusExpander",
            () => TelemetryCorpusEnabled,
            value => TelemetryCorpusEnabled = value,
            defaultValue: () => new TelemetrySettings().CorpusEnabled,
            confirmOnEnable: TelemetryConsent.RequestCorpus,
            children:
            [
                Setting.Toggle("GeneralAudioCorpusCard",
                    () => RecordAudioCorpus,
                    value => RecordAudioCorpus = value,
                    defaultValue: () => new TelemetrySettings().RecordAudioCorpus,
                    confirmOnEnable: TelemetryConsent.RequestAudioCorpus),
                Setting.Radio("GeneralAudioCorpusContentCard",
                    () => AudioCorpusContentIndex,
                    value => AudioCorpusContentIndex = value,
                    options:
                    [
                        (0, "GeneralAudioCorpusContentMatch"),
                        (1, "GeneralAudioCorpusContentRaw"),
                    ],
                    visibleWhen: () => RecordAudioCorpus,
                    defaultValue: () => (int)new TelemetrySettings().AudioCorpusContent),
            ]),
    ];

    public void TurnOff()
    {
        RecordAudioCorpus = false;
        TelemetryCorpusEnabled = false;
    }

    public static DiagnosticsContribution Contribution(int order) => new(
        "transcription", order,
        () =>
        {
            var model = new TranscriptionTelemetryViewModel();
            return new DiagnosticsSource(model, model.Settings, model.Load, model.TurnOff);
        });
}
