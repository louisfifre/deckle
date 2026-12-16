namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private static int ChooseCaptureRateHz(string workId)
    {
        DeckleAmbientSource.Log.CaptureRateChosen(workId, AmbientCaptureCap.CaptureHz);
        return AmbientCaptureCap.CaptureHz;
    }
}
