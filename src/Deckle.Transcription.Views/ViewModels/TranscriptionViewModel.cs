using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Settings;

namespace Deckle.Transcription.Views;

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
        VadEnabled = true;
        StreamingEnabled = false;
        MaxRecordingDurationSeconds = new Deckle.Audio.CaptureSettings().MaxRecordingDurationSeconds;

        var speechTrim = new SpeechTrimSettings();
        VadThreshold = speechTrim.Threshold;
        VadMinSilenceDurationMs = speechTrim.MinSilenceDurationMs;
        VadSpeechPadMs = speechTrim.SpeechPadMs;

        var segmenter = new EnergySegmenterSettings();
        SegHangoverMaxMs = segmenter.HangoverMaxMs;
        SegHangoverMinMs = segmenter.HangoverMinMs;
        SegHangoverRampStartMs = segmenter.HangoverRampStartMs;
        SegHangoverRampEndMs = segmenter.HangoverRampEndMs;
        SegMarginMs = segmenter.MarginMs;
        SegCurveX1 = segmenter.HangoverCurveX1;
        SegCurveY1 = segmenter.HangoverCurveY1;
        SegCurveX2 = segmenter.HangoverCurveX2;
        SegCurveY2 = segmenter.HangoverCurveY2;
        MinSpeechMs = new StreamingSettings().MinSpeechMs;
        SeedLexicon();

        var overlay = new OverlaySettings();
        OverlayEnabled = overlay.Enabled;
        OverlayFadeOnProximity = overlay.FadeOnProximity;
        OverlayPosition = overlay.Position;
        TranscriptPanelSide = NormalizeTranscriptPanelSide(overlay.TranscriptPanelSide);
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
            VadEnabled = s.Streaming.SpeechTrim.Enabled;
            VadThreshold = s.Streaming.SpeechTrim.Threshold;
            VadMinSilenceDurationMs = s.Streaming.SpeechTrim.MinSilenceDurationMs;
            VadSpeechPadMs = s.Streaming.SpeechTrim.SpeechPadMs;

            StreamingEnabled = s.Streaming.Strategy == PipelineStrategyKind.Streaming;
            SegHangoverMaxMs = s.Streaming.Segmenter.HangoverMaxMs;
            SegHangoverMinMs = s.Streaming.Segmenter.HangoverMinMs;
            SegHangoverRampStartMs = s.Streaming.Segmenter.HangoverRampStartMs;
            SegHangoverRampEndMs = s.Streaming.Segmenter.HangoverRampEndMs;
            SegCurveX1 = s.Streaming.Segmenter.HangoverCurveX1;
            SegCurveY1 = s.Streaming.Segmenter.HangoverCurveY1;
            SegCurveX2 = s.Streaming.Segmenter.HangoverCurveX2;
            SegCurveY2 = s.Streaming.Segmenter.HangoverCurveY2;
            SegMarginMs = s.Streaming.Segmenter.MarginMs;
            MinSpeechMs = s.Streaming.MinSpeechMs;
            LoadLexicon(s);

            MaxRecordingDurationSeconds = Deckle.Audio.CaptureSettingsService.Instance.Current.MaxRecordingDurationSeconds;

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

        s.Streaming.SpeechTrim.Enabled = VadEnabled;
        s.Streaming.SpeechTrim.Threshold = (float)VadThreshold;
        s.Streaming.SpeechTrim.MinSilenceDurationMs = (int)VadMinSilenceDurationMs;
        s.Streaming.SpeechTrim.SpeechPadMs = (int)VadSpeechPadMs;


        s.Streaming.Strategy = StreamingEnabled
            ? PipelineStrategyKind.Streaming
            : PipelineStrategyKind.Monolithic;
        if (!double.IsNaN(SegHangoverMaxMs))       s.Streaming.Segmenter.HangoverMaxMs       = (int)SegHangoverMaxMs;
        if (!double.IsNaN(SegHangoverMinMs))       s.Streaming.Segmenter.HangoverMinMs       = (int)SegHangoverMinMs;
        if (!double.IsNaN(SegHangoverRampStartMs)) s.Streaming.Segmenter.HangoverRampStartMs = (int)SegHangoverRampStartMs;
        if (!double.IsNaN(SegHangoverRampEndMs))   s.Streaming.Segmenter.HangoverRampEndMs   = (int)SegHangoverRampEndMs;
        if (!double.IsNaN(SegCurveX1))             s.Streaming.Segmenter.HangoverCurveX1     = SegCurveX1;
        if (!double.IsNaN(SegCurveY1))             s.Streaming.Segmenter.HangoverCurveY1     = SegCurveY1;
        if (!double.IsNaN(SegCurveX2))             s.Streaming.Segmenter.HangoverCurveX2     = SegCurveX2;
        if (!double.IsNaN(SegCurveY2))             s.Streaming.Segmenter.HangoverCurveY2     = SegCurveY2;
        if (!double.IsNaN(SegMarginMs))           s.Streaming.Segmenter.MarginMs            = (int)SegMarginMs;
        if (!double.IsNaN(MinSpeechMs))            s.Streaming.MinSpeechMs                   = (int)MinSpeechMs;

        PushLexicon(s);

        TranscriptionSettingsService.Instance.Save();
    }
}
