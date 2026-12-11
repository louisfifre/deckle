namespace Deckle.Llm.Rewrite;

public enum ParagraphRewriteHostAction { None, Start, Stop }

public static class ParagraphRewriteHostPlan
{
    public static bool ShouldRun(bool enabled, ParagraphRewriteAvailability availability) =>
        enabled && availability == ParagraphRewriteAvailability.Available;

    public static ParagraphRewriteHostAction Next(
        bool running, bool enabled, ParagraphRewriteAvailability availability)
    {
        bool shouldRun = ShouldRun(enabled, availability);
        if (shouldRun == running) return ParagraphRewriteHostAction.None;
        return shouldRun ? ParagraphRewriteHostAction.Start : ParagraphRewriteHostAction.Stop;
    }
}
