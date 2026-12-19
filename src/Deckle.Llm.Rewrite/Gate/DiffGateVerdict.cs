namespace Deckle.Llm.Rewrite;

public enum DiffEditRuling
{
    Match,

    AllowedReplacement,

    AllowedInsertion,

    AllowedDeletion,

    RejectedReplacement,

    RejectedInsertion,

    RejectedDeletion,
}

public readonly record struct DiffEdit(DiffEditRuling Ruling, string Original, string Rewritten)
{
    public bool IsAllowed => Ruling
        is DiffEditRuling.Match
        or DiffEditRuling.AllowedReplacement
        or DiffEditRuling.AllowedInsertion
        or DiffEditRuling.AllowedDeletion;
}

public sealed class DiffGateVerdict
{
    public DiffGateVerdict(IReadOnlyList<DiffEdit> edits)
    {
        Edits = edits;
        bool accepted = true;
        bool identity = true;
        foreach (var edit in edits)
        {
            if (!edit.IsAllowed) accepted = false;
            if (edit.Ruling != DiffEditRuling.Match) identity = false;
        }
        Accepted = accepted;
        IsIdentity = identity;
    }

    public bool Accepted { get; }

    public bool IsIdentity { get; }

    public IReadOnlyList<DiffEdit> Edits { get; }
}
