using Deckle.Llm.Rewrite;

namespace Deckle.Transcription;

internal sealed record RewriteStepPlan(
    RewriteProfile? Forced, IReadOnlyList<PlannedStep> Steps, bool WhileSpeaking = false)
{
    public static readonly RewriteStepPlan None = new(null, []);

    public bool RewritesWhileSpeaking =>
        Forced is null && WhileSpeaking && Steps.Any(step => step.Profile is not null);

    public int FirstBlockChars =>
        Steps.FirstOrDefault(step => step.Profile is not null).BlockChars is var chars and > 0
            ? chars
            : DictationRewriteSettings.DefaultBlockChars;

    public int StartChars
    {
        get
        {
            if (Forced is not null) return 0;
            foreach (PlannedStep step in Steps)
                if (step.Profile is not null) return step.FromChars;
            return 0;
        }
    }

    public PlannedStep? Highest(int rawChars)
    {
        for (int i = Steps.Count - 1; i >= 0; i--)
        {
            PlannedStep step = Steps[i];
            if (rawChars >= step.FromChars && step.Profile is not null) return step;
        }
        return null;
    }

    public string? MissingProfileAbove(int rawChars)
    {
        PlannedStep? taken = Highest(rawChars);
        for (int i = Steps.Count - 1; i >= 0; i--)
        {
            PlannedStep step = Steps[i];
            if (taken is { } t && step.Index <= t.Index) break;
            if (rawChars >= step.FromChars && step.Profile is null) return step.ProfileId;
        }
        return null;
    }
}

internal readonly record struct PlannedStep(
    int Index, int FromChars, string ProfileId, RewriteProfile? Profile, int BlockChars);

internal static class RewriteProfileSelection
{
    public static RewriteStepPlan ForTake(
        LlmSettings settings, string? forcedProfileId, bool streamingTranscription)
    {
        if (!string.IsNullOrEmpty(forcedProfileId)
            && settings.Profiles.Find(profile => profile.Id == forcedProfileId) is { } forced)
            return new RewriteStepPlan(forced, []);

        DictationRewriteSettings? dictation = settings.Dictation;
        if (dictation is not { Enabled: true } || dictation.Steps is not { Count: > 0 } steps)
            return RewriteStepPlan.None;

        var planned = new List<PlannedStep>(steps.Count);
        for (int i = 0; i < steps.Count; i++)
        {
            RewriteStep step = steps[i];
            planned.Add(new PlannedStep(
                i,
                step.FromChars,
                step.ProfileId,
                settings.Profiles.Find(profile => profile.Id == step.ProfileId),
                Math.Clamp(step.BlockChars, DictationRewriteSettings.MinBlockChars, DictationRewriteSettings.MaxBlockChars)));
        }
        return new RewriteStepPlan(null, planned, streamingTranscription && dictation.RewriteWhileSpeaking);
    }
}
