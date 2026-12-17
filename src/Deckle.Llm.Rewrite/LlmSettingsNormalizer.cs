using System;
using System.Collections.Generic;
using System.Linq;

namespace Deckle.Llm.Rewrite;

public static class LlmSettingsNormalizer
{
    public static bool Apply(LlmSettings s)
    {
        bool master = FoldMasterSwitch(s);
        bool profiles = RepairProfileReferences(s);
        bool dictation = NormalizeDictation(s);
        bool prompts = NormalizePromptLineBreaks(s);
        return master || profiles || dictation || prompts;
    }

    public static bool NormalizePromptLineBreaks(LlmSettings s)
    {
        bool changed = false;
        foreach (RewriteProfile profile in s.Profiles)
        {
            if (profile.SystemPrompt is not { } prompt) continue;
            string mended = prompt.ReplaceLineEndings("\n");
            if (mended == prompt) continue;
            profile.SystemPrompt = mended;
            changed = true;
        }
        return changed;
    }

    public static bool FoldMasterSwitch(LlmSettings s)
    {
        if (s.Enabled is not { } enabled) return false;
        if (!enabled && s.Dictation is not null) s.Dictation.Enabled = false;
        s.Enabled = null;
        return true;
    }

    public static void RemoveProfileFromSteps(LlmSettings s, string removedId)
    {
        List<RewriteStep> steps = s.Dictation.Steps;
        if (steps.Count == 0) return;

        steps.RemoveAll(step => step != steps[0] && step.ProfileId == removedId);
        if (steps[0].ProfileId == removedId)
            steps[0].ProfileId = s.Profiles.FirstOrDefault(p => p.Id != removedId)?.Id ?? "";
    }

    public static bool NormalizeDictation(LlmSettings s)
    {
        bool changed = false;
        if (s.Dictation is null)
        {
            s.Dictation = new DictationRewriteSettings();
            changed = true;
        }
        DictationRewriteSettings d = s.Dictation;
        if (d.Steps is null)
        {
            d.Steps = new List<RewriteStep>();
            changed = true;
        }
        d.Steps.RemoveAll(step => step is null);

        if (d.Steps.Count == 0)
        {
            d.Steps.Add(new RewriteStep { FromChars = 0, BlockChars = DictationRewriteSettings.DefaultBlockChars });
            changed = true;
        }

        RewriteStep first = d.Steps[0];
        if (string.IsNullOrEmpty(first.ProfileId) && s.Profiles.Count > 0)
        {
            first.ProfileId = s.Profiles[0].Id;
            changed = true;
        }

        var normalized = new List<RewriteStep> { Normalized(first, DictationRewriteSettings.Snap(first.FromChars)) };
        int previous = normalized[0].FromChars;
        foreach (RewriteStep step in d.Steps.Skip(1).OrderBy(step => step.FromChars))
        {
            int snapped = DictationRewriteSettings.Snap(step.FromChars);
            if (snapped <= previous) snapped = DictationRewriteSettings.Above(previous);
            if (snapped > DictationRewriteSettings.MaxChars) continue;
            normalized.Add(Normalized(step, snapped));
            previous = snapped;
        }

        bool stepsChanged = normalized.Count != d.Steps.Count
            || normalized.Where((step, i) =>
                step.FromChars != d.Steps[i].FromChars
                || step.ProfileId != d.Steps[i].ProfileId
                || step.BlockChars != d.Steps[i].BlockChars).Any();
        if (stepsChanged)
        {
            d.Steps = normalized;
            changed = true;
        }

        return changed;

        static RewriteStep Normalized(RewriteStep step, int fromChars) => new()
        {
            ProfileId = step.ProfileId ?? "",
            FromChars = fromChars,
            BlockChars = step.BlockChars > 0
                ? DictationRewriteSettings.SnapBlock(step.BlockChars)
                : DictationRewriteSettings.DefaultBlockChars,
        };
    }

    public static bool RepairProfileReferences(LlmSettings s)
    {
        bool mutated = false;

        foreach (var p in s.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Id))
            {
                p.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
                mutated = true;
            }
        }

        return mutated;
    }
}
