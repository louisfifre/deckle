using Deckle.Diagnostics;

namespace Deckle.App;

internal sealed class HudFeedbackSink : ILogSink
{
    public const string CanonicalEventName = "UserFeedbackEmitted";

    private readonly IHudFeedbackSink _sink;

    public HudFeedbackSink(IHudFeedbackSink sink)
    {
        _sink = sink;
    }

    public bool Wants(EventEntry entry) =>
        string.Equals(entry.EventName, CanonicalEventName, System.StringComparison.Ordinal);

    public void Write(EventEntry entry)
    {
        int severity = entry.Payload.TryGetValue("severity", out var s) && s is int si ? si : 0;
        string title = entry.Payload.TryGetValue("title", out var t) ? t as string ?? string.Empty : string.Empty;
        string body  = entry.Payload.TryGetValue("body",  out var b) ? b as string ?? string.Empty : string.Empty;
        int role     = entry.Payload.TryGetValue("role",  out var r) && r is int ri ? ri : 0;

        _sink.Write(new FeedbackEntry(title, body, severity, role));
    }
}
