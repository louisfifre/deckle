namespace Deckle.Mail.Hub;

public static class MailRail
{
    public static IReadOnlyList<RailEntry> Build(TriageSession session, Func<string, bool> isExpanded)
    {
        var entries = new List<RailEntry>
        {
            new(RailEntryKind.Triage, MailDestination.Triage, null, null),
        };
        if (session.HasActivity)
            entries.Add(new(RailEntryKind.Activity, MailDestination.Activity(), null, null));

        foreach (Mailbox mailbox in session.Mailboxes)
        {
            string label = MailNames.Mailbox(mailbox);
            int total = session.WaitingCount(MailFilter.Mailbox(mailbox.Id));
            bool fails = mailbox.Connection == MailboxConnection.CannotConnect;

            if (!mailbox.IsGroup)
            {
                entries.Add(new(RailEntryKind.Mailbox, MailDestination.Mailbox(mailbox.Id), label, Count(total))
                {
                    MailboxId = mailbox.Id,
                    CannotConnect = fails,
                });
                continue;
            }

            bool expanded = isExpanded(mailbox.Id);
            var children = new List<RailEntry>
            {
                new(RailEntryKind.Inbox, MailDestination.Mailbox(mailbox.Id), null, Count(total)) { MailboxId = mailbox.Id },
            };
            foreach (MailAlias alias in mailbox.Aliases)
            {
                children.Add(new(RailEntryKind.Alias, MailDestination.Alias(mailbox.Id, alias.Id),
                    MailNames.Alias(alias, mailbox.NamesAliasesFromAddress),
                    Count(session.WaitingCount(MailFilter.Alias(mailbox.Id, alias.Id))))
                {
                    MailboxId = mailbox.Id,
                    AliasId = alias.Id,
                });
            }
            entries.Add(new(RailEntryKind.Group, null, label, expanded ? null : Count(total))
            {
                MailboxId = mailbox.Id,
                CannotConnect = fails,
                Children = children,
            });
        }

        entries.Add(new(RailEntryKind.Settings, MailDestination.Settings, null, null));
        return entries;
    }

    private static int? Count(int n) => n > 0 ? n : null;

    public static string Shape(IReadOnlyList<RailEntry> entries)
    {
        var shape = new System.Text.StringBuilder();
        void Add(IEnumerable<RailEntry> list)
        {
            foreach (RailEntry e in list)
            {
                shape.Append(e.Kind).Append('|').Append(e.MailboxId).Append('|')
                     .Append(e.AliasId).Append('|').Append(e.Label).Append('\n');
                Add(e.Children);
            }
        }
        Add(entries);
        return shape.ToString();
    }
}

public sealed record RailEntry(RailEntryKind Kind, MailDestination? Destination, string? Label, int? Count)
{
    public string? MailboxId { get; init; }
    public string? AliasId { get; init; }
    public bool CannotConnect { get; init; }
    public IReadOnlyList<RailEntry> Children { get; init; } = [];
}

public enum RailEntryKind
{
    Triage,
    Activity,
    Group,
    Mailbox,
    Inbox,
    Alias,
    Settings,
}
