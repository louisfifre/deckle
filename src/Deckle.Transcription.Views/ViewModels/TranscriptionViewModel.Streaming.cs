using CommunityToolkit.Mvvm.ComponentModel;

namespace Deckle.Transcription.Views;

public partial class TranscriptionViewModel
{
    // The Vad* values drive the Silero ONNX trim (Streaming.SpeechTrim).
    [ObservableProperty]
    public partial double VadThreshold { get; set; }

    [ObservableProperty]
    public partial double VadMinSilenceDurationMs { get; set; }

    [ObservableProperty]
    public partial double VadSpeechPadMs { get; set; }

    partial void OnVadThresholdChanged(double value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    partial void OnVadMinSilenceDurationMsChanged(double value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    partial void OnVadSpeechPadMsChanged(double value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    [ObservableProperty]
    public partial bool StreamingEnabled { get; set; }

    partial void OnStreamingEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    // The two lengths that cut every recording (Streaming.Segmenter), in
    // milliseconds, whatever the streaming switch says.
    [ObservableProperty]
    public partial double CutSilenceMs { get; set; }

    [ObservableProperty]
    public partial double ParagraphPauseMs { get; set; }

    partial void OnCutSilenceMsChanged(double value)
    {
        if (_isSyncing || double.IsNaN(value)) return;
        PushToSettings();
    }

    partial void OnParagraphPauseMsChanged(double value)
    {
        if (_isSyncing || double.IsNaN(value)) return;
        PushToSettings();
    }
}
