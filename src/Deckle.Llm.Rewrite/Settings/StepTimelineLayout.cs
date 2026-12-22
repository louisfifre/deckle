namespace Deckle.Llm.Rewrite;

public sealed record StepTimelineLayout(
    int LengthChars,
    IReadOnlyList<TimelineStep> Steps,
    bool WhileSpeaking)
{
    private const int MinLengthChars = 2000;

    public static StepTimelineLayout For(
        DictationRewriteSettings dictation,
        Func<string, string?> profileName,
        bool transcriptionStreams)
    {
        bool whileSpeaking = transcriptionStreams && dictation.RewriteWhileSpeaking;
        List<RewriteStep> steps = dictation.Steps;
        int lastStart = steps.Count > 0 ? steps[^1].FromChars : 0;
        int length = Math.Max(lastStart + lastStart / 2, MinLengthChars);

        var shown = new List<TimelineStep>(steps.Count);
        for (int i = 0; i < steps.Count; i++)
        {
            RewriteStep step = steps[i];
            int from = step.FromChars;
            int to = i + 1 < steps.Count ? steps[i + 1].FromChars : length;
            int block = Math.Clamp(step.BlockChars,
                DictationRewriteSettings.MinBlockChars, DictationRewriteSettings.MaxBlockChars);

            var spans = new List<TimelineSpan>();
            if (whileSpeaking)
                for (int start = from / block * block; start < to; start += block)
                    spans.Add(new TimelineSpan(Math.Max(start, from), Math.Min(start + block, to)));
            else
                spans.Add(new TimelineSpan(from, to));

            shown.Add(new TimelineStep(profileName(step.ProfileId) ?? step.ProfileId, from, to, block, spans));
        }

        return new StepTimelineLayout(length, shown, whileSpeaking);
    }
}

public sealed record TimelineStep(
    string Name, int FromChars, int ToChars, int BlockChars, IReadOnlyList<TimelineSpan> Spans);

public sealed record TimelineSpan(int FromChars, int ToChars);
