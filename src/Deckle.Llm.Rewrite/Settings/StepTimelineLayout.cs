using System.Linq;

namespace Deckle.Llm.Rewrite;

public sealed record StepTimelineLayout(
    int AxisChars,
    IReadOnlyList<int> Ticks,
    IReadOnlyList<TimelineRow> Rows,
    bool WhileSpeaking)
{
    private const int MinAxisChars = 2000;
    private const int MaxIntervals = 3;

    public static StepTimelineLayout For(
        DictationRewriteSettings dictation,
        Func<string, string?> profileName,
        bool transcriptionStreams)
    {
        bool whileSpeaking = transcriptionStreams && dictation.RewriteWhileSpeaking;
        List<RewriteStep> steps = dictation.Steps;
        int lastStart = steps.Count > 0 ? steps[^1].FromChars : 0;

        int raw = Math.Max(lastStart + lastStart / 2, MinAxisChars);
        int interval = Interval(raw);
        int axis = (raw + interval - 1) / interval * interval;
        List<int> ticks = Enumerable.Range(0, axis / interval + 1).Select(i => i * interval).ToList();

        var rows = new List<TimelineRow>(steps.Count);
        for (int i = 0; i < steps.Count; i++)
        {
            RewriteStep step = steps[i];
            int from = step.FromChars;
            int to = i + 1 < steps.Count ? steps[i + 1].FromChars : axis;
            int block = Math.Clamp(step.BlockChars,
                DictationRewriteSettings.MinBlockChars, DictationRewriteSettings.MaxBlockChars);

            var spans = new List<TimelineSpan>();
            if (whileSpeaking)
            {
                for (int start = 0; start < to; start += block)
                {
                    int end = Math.Min(start + block, to);
                    spans.Add(new TimelineSpan(start, end, Pale: end <= from));
                }
            }
            else
            {
                spans.Add(new TimelineSpan(from, to, Pale: false));
            }

            rows.Add(new TimelineRow(profileName(step.ProfileId) ?? step.ProfileId, from, to, block, spans));
        }

        return new StepTimelineLayout(axis, ticks, rows, whileSpeaking);
    }

    private static int Interval(int length)
    {
        for (int decade = 100; ; decade *= 10)
            foreach (int factor in (ReadOnlySpan<int>)[1, 2, 5])
                if (decade * factor * MaxIntervals >= length) return decade * factor;
    }
}

public sealed record TimelineRow(
    string Name, int FromChars, int ToChars, int BlockChars, IReadOnlyList<TimelineSpan> Spans);

public sealed record TimelineSpan(int FromChars, int ToChars, bool Pale);
