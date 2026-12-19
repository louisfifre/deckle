using Deckle.Diagnostics;

namespace Deckle.Orchestration;

public sealed class AppliedProfile
{
    private readonly IReadOnlyList<RuleRestore> _restores;
    private int _restored;

    internal AppliedProfile(string entryId, IReadOnlyList<string> effects, IReadOnlyList<RuleRestore> restores)
    {
        EntryId = entryId;
        Effects = effects;
        _restores = restores;
    }

    public static AppliedProfile Empty(string entryId) => new(entryId, [], []);

    public string EntryId { get; }

    public IReadOnlyList<string> Effects { get; }

    public int Changes => _restores.Count;

    public void Restore()
    {
        if (Interlocked.Exchange(ref _restored, 1) == 1) return;
        if (_restores.Count == 0) return;

        int restored = RunInReverse(EntryId, _restores);

        if (restored == _restores.Count) DeckleOrchestrationSource.Log.ProfileRestored(EntryId, restored);
        DeckleOrchestrationSource.Log.ProfileRestoredDetail(EntryId, restored, _restores.Count);
    }

    internal static int RunInReverse(string entryId, IReadOnlyList<RuleRestore> restores)
    {
        int succeeded = 0;
        for (int i = restores.Count - 1; i >= 0; i--)
        {
            RuleRestore restore = restores[i];
            try
            {
                restore.Action();
                succeeded++;
            }
            catch (Exception ex)
            {
                DeckleOrchestrationSource.Log.RuleRestoreFailed(
                    entryId, restore.Effect, ExceptionTypeName.Of(ex), ex.Message);
            }
        }
        return succeeded;
    }
}

internal sealed record RuleRestore(string Effect, Action Action);
