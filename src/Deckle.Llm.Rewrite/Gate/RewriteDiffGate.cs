namespace Deckle.Llm.Rewrite;

public static class RewriteDiffGate
{
    internal const int FormDistanceCap = 3;

    internal const int FormDistancePercent = 25;

    internal static int FormDistanceBound(int length)
        => Math.Min(FormDistanceCap, Math.Max(1, length * FormDistancePercent / 100));

    public static DiffGateVerdict Evaluate(string original, string rewritten)
    {
        var a = GateTokenizer.Tokenize(original ?? "");
        var b = GateTokenizer.Tokenize(rewritten ?? "");
        return new DiffGateVerdict(DiffAlignment.Align(a, b));
    }
}
