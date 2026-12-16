namespace Deckle.App;

internal interface IHudFeedbackSink
{
    void Write(FeedbackEntry entry);
}

internal sealed record FeedbackEntry(
    string Title,
    string Body,
    int Severity,
    int Role);
