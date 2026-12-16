namespace Deckle.App;

internal sealed class AppHudFeedbackSink : IHudFeedbackSink
{
    private readonly System.Action<int, string, string> _onReplacement;
    private readonly System.Action<int, string, string> _onOverlay;

    public AppHudFeedbackSink(
        System.Action<int, string, string> onReplacement,
        System.Action<int, string, string> onOverlay)
    {
        _onReplacement = onReplacement;
        _onOverlay = onOverlay;
    }

    public void Write(FeedbackEntry entry)
    {
        switch (entry.Role)
        {
            case 1: _onOverlay(entry.Severity, entry.Title, entry.Body); break;
            default: _onReplacement(entry.Severity, entry.Title, entry.Body); break;
        }
    }
}
