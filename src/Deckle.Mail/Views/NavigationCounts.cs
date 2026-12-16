namespace Deckle.Mail;

public sealed record MailboxCounts(int? Mailbox, int? Inbox, IReadOnlyDictionary<string, int?> Aliases);

public static class NavigationCounts
{
    public static MailboxCounts For(TriageState state, Mailbox mailbox, bool folded)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(mailbox);

        var total = Waiting(state, MailScope.Mailbox(mailbox.Id));
        var noAliases = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        if (!mailbox.IsGroup)
        {
            return new MailboxCounts(total, null, noAliases);
        }

        if (folded)
        {
            return new MailboxCounts(total, null, noAliases);
        }

        var aliases = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        foreach (var alias in mailbox.Aliases)
        {
            aliases.TryAdd(alias.Address, Waiting(state, MailScope.Alias(mailbox.Id, alias.Address)));
        }

        return new MailboxCounts(null, total, aliases);
    }

    private static int? Waiting(TriageState state, MailScope scope)
    {
        var count = state.Subjects.Values.Count(subject =>
            subject.Place == MailPlace.Triage && subject.Stage == SubjectStage.Open && scope.Contains(subject));
        return count == 0 ? null : count;
    }
}
