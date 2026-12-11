namespace Deckle.Mail;

public sealed record TriageChange(TriageState State, IReadOnlyList<MailIntent> Intents)
{
    public bool IsUnchanged { get; private init; }

    internal static TriageChange Unchanged(TriageState state) => new(state, []) { IsUnchanged = true };
}
