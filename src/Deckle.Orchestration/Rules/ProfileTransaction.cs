using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public static class ProfileTransaction
{
    public static AppliedProfile Apply(AppEntry entry, IReadOnlyList<IRuleEffect> effects)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(effects);

        var applied = new List<string>();
        var restores = new List<RuleRestore>();

        foreach (IRuleEffect effect in effects)
        {
            try
            {
                if (!effect.AppliesTo(entry)) continue;
                applied.Add(effect.Name);
                if (effect.Apply(entry) is { } restore)
                    restores.Add(new RuleRestore(effect.Name, restore));
            }
            catch (Exception ex)
            {
                AppliedProfile.RunInReverse(entry.Id, restores);
                DeckleOrchestrationSource.Log.RuleApplyFailed(
                    entry.Id, effect.Name, ExceptionTypeName.Of(ex), ex.Message);
                return AppliedProfile.Empty(entry.Id);
            }
        }

        if (applied.Count == 0) return AppliedProfile.Empty(entry.Id);

        if (restores.Count > 0) DeckleOrchestrationSource.Log.ProfileApplied(entry.Id, restores.Count);
        DeckleOrchestrationSource.Log.ProfileAppliedDetail(entry.Id, string.Join(",", applied), restores.Count);
        return new AppliedProfile(entry.Id, applied, restores);
    }
}
