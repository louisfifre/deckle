using System;
using System.Collections.Generic;

namespace Deckle.Vad;

internal static class SileroSpeechTimestamps
{
    public const int SampleRate = 16000;
    public const int WindowSamples = 512;

    public static List<SpeechSegment> Compute(
        IReadOnlyList<float> probs, int audioLengthSamples, SileroVadOptions options)
    {
        float threshold = options.Threshold;
        float negThreshold = MathF.Max(threshold - 0.15f, 0.01f);
        double minSpeech  = SampleRate * options.MinSpeechDurationMs  / 1000.0;
        double minSilence = SampleRate * options.MinSilenceDurationMs / 1000.0;
        int    speechPad  = (int)(SampleRate * options.SpeechPadMs    / 1000.0);

        var speeches = new List<SpeechSegment>();
        bool triggered = false;
        int curStart = 0;
        double tempEnd = 0;

        for (int i = 0; i < probs.Count; i++)
        {
            float p = probs[i];
            int cur = WindowSamples * i;

            if (p >= threshold && tempEnd != 0)
                tempEnd = 0;

            if (p >= threshold && !triggered)
            {
                triggered = true;
                curStart = cur;
                continue;
            }

            if (p < negThreshold && triggered)
            {
                if (tempEnd == 0) tempEnd = cur;
                if (cur - tempEnd < minSilence) continue;
                int end = (int)tempEnd;
                if (end - curStart > minSpeech)
                    speeches.Add(new SpeechSegment(curStart, end));
                triggered = false;
                tempEnd = 0;
            }
        }

        if (triggered && audioLengthSamples - curStart > minSpeech)
            speeches.Add(new SpeechSegment(curStart, audioLengthSamples));

        ApplyPadding(speeches, audioLengthSamples, speechPad);
        return speeches;
    }

    private static void ApplyPadding(List<SpeechSegment> speeches, int audioLen, int pad)
    {
        for (int i = 0; i < speeches.Count; i++)
        {
            int start = speeches[i].StartSample;
            int end   = speeches[i].EndSample;

            if (i == 0)
                start = Math.Max(0, start - pad);

            if (i != speeches.Count - 1)
            {
                SpeechSegment next = speeches[i + 1];
                int gap = next.StartSample - end;
                if (gap < 2 * pad)
                {
                    end = end + gap / 2;
                    speeches[i + 1] = next with { StartSample = Math.Max(0, next.StartSample - gap / 2) };
                }
                else
                {
                    end = Math.Min(audioLen, end + pad);
                    speeches[i + 1] = next with { StartSample = Math.Max(0, next.StartSample - pad) };
                }
            }
            else
            {
                end = Math.Min(audioLen, end + pad);
            }

            speeches[i] = new SpeechSegment(start, end);
        }
    }
}
