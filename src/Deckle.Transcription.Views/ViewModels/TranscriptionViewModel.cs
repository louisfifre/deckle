using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Settings;

namespace Deckle.Transcription.Views;

// ViewModel for TranscriptionPage. Load() pulls from the settings POCOs, property
// changes push back via PushToSettings(); _isSyncing prevents re-saving during
// Load().
//
// NumberBox-bound properties are double (NumberBox.Value type). The NaN guards
// in the change handlers and PushToSettings prevent saving when the user clears
// a field.
//
// Partial properties (not fields) for WinRT/AOT compatibility (MVVMTK0045).
public partial class TranscriptionViewModel : ObservableObject
{
    private bool _isSyncing;

    public TranscriptionViewModel()
    {
        _isSyncing = true;

        ModelsDirectory = "";
        var engine = new EngineSettings();
        ParakeetModelDirectory = engine.ParakeetModelDirectory;
        ParakeetEncoder = engine.ParakeetEncoder;
        UseGpu = engine.UseGpu;
        StreamingEnabled = false;
        MaxRecordingDurationSeconds = new Deckle.Audio.CaptureSettings().MaxRecordingDurationSeconds;

        // Speech-trim seeds read from the POCO initializers (their single
        // source), overwritten by Load().
        var speechTrim = new SpeechTrimSettings();
        VadThreshold = speechTrim.Threshold;
        VadMinSilenceDurationMs = speechTrim.MinSilenceDurationMs;
        VadSpeechPadMs = speechTrim.SpeechPadMs;

        var segmenter = new SegmenterSettings();
        CutSilenceMs = segmenter.CutSilenceMs;
        ParagraphPauseMs = segmenter.ParagraphPauseMs;

        SeedLexicon();

        // Dictation-experience seeds from the shell POCO initializers (the single
        // source the shell's SettingsService persists), overwritten by Load().
        var overlay = new OverlaySettings();
        OverlayEnabled = overlay.Enabled;
        OverlayFadeOnProximity = overlay.FadeOnProximity;
        OverlayPosition = overlay.Position;
        TranscriptPanelSide = NormalizeTranscriptPanelSide(overlay.TranscriptPanelSide);

        // The dataset consents (latency, corpus) live in TranscriptionTelemetryViewModel,
        // composed on the Diagnostics page.

        // _isSyncing stays true until Load(), so no setter saves the seeds.
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var s = TranscriptionSettingsService.Instance.Current;
            ModelsDirectory = s.ModelsDirectory;
            ParakeetModelDirectory = s.Engine.ParakeetModelDirectory;
            ParakeetEncoder = s.Engine.ParakeetEncoder;
            UseGpu = s.Engine.UseGpu;
            VadThreshold = s.Streaming.SpeechTrim.Threshold;
            VadMinSilenceDurationMs = s.Streaming.SpeechTrim.MinSilenceDurationMs;
            VadSpeechPadMs = s.Streaming.SpeechTrim.SpeechPadMs;
            CutSilenceMs = s.Streaming.Segmenter.CutSilenceMs;
            ParagraphPauseMs = s.Streaming.Segmenter.ParagraphPauseMs;

            StreamingEnabled = s.Streaming.Strategy == PipelineStrategyKind.Streaming;
            LoadLexicon(s);

            // The recording cap lives in the capture settings, not here.
            MaxRecordingDurationSeconds = Deckle.Audio.CaptureSettingsService.Instance.Current.MaxRecordingDurationSeconds;

            // The shell's SettingsService persists these, not TranscriptionSettings.
            var shell = SettingsService.Instance.Current;
            OverlayEnabled = shell.Overlay.Enabled;
            OverlayFadeOnProximity = shell.Overlay.FadeOnProximity;
            OverlayPosition = shell.Overlay.Position;
            TranscriptPanelSide = NormalizeTranscriptPanelSide(shell.Overlay.TranscriptPanelSide);
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PushToSettings()
    {
        var s = TranscriptionSettingsService.Instance.Current;

        s.ModelsDirectory = ModelsDirectory;
        s.Engine.ParakeetModelDirectory = ParakeetModelDirectory;
        s.Engine.ParakeetEncoder = ParakeetEncoder;
        s.Engine.UseGpu = UseGpu;

        s.Streaming.SpeechTrim.Threshold = (float)VadThreshold;
        s.Streaming.SpeechTrim.MinSilenceDurationMs = (int)VadMinSilenceDurationMs;
        s.Streaming.SpeechTrim.SpeechPadMs = (int)VadSpeechPadMs;
        if (!double.IsNaN(CutSilenceMs)) s.Streaming.Segmenter.CutSilenceMs = (int)Math.Round(CutSilenceMs);
        if (!double.IsNaN(ParagraphPauseMs)) s.Streaming.Segmenter.ParagraphPauseMs = (int)Math.Round(ParagraphPauseMs);

        s.Streaming.Strategy = StreamingEnabled
            ? PipelineStrategyKind.Streaming
            : PipelineStrategyKind.Monolithic;

        PushLexicon(s);

        TranscriptionSettingsService.Instance.Save();
    }
}
