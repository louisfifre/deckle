using Deckle.Hud;
using Deckle.Transcription;

namespace Deckle.App;

public partial class App
{
    private TranscriptPanelWindow? _transcriptPanel;

    private void InitializeTranscriptPanel()
    {
        var hud = _hudWindow!;
        var panel = new TranscriptPanelWindow(_cursorSignal!);
        _transcriptPanel = panel;

        hud.MainHudVisibilityChanged += (_, visible) =>
        {
            if (visible) panel.ShowAgain();
            else panel.Hide();
        };

        var engine = _engine;
        if (engine is null) return;

        engine.StatusChanged += _ =>
        {
            if (engine.IsRecording) panel.BeginTake();
        };
        engine.TranscriptChanged += snapshot =>
            panel.SetText(snapshot.Text, snapshot.Kind == TranscriptChangeKind.Revised);
        engine.TranscriptionFinished += _ => panel.EndTake();
    }
}
