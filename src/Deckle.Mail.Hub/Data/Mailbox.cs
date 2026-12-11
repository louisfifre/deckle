namespace Deckle.Mail.Hub;

public sealed record Mailbox(
    string Id,
    string Address,
    string? GivenName,
    IReadOnlyList<MailAlias> Aliases,
    MailboxConnection Connection,
    bool HasSavedPassword,
    MailServer Server,
    bool SortsByAlias,
    bool NamesAliasesFromAddress,
    DateTimeOffset ShownAsOf)
{
    public bool IsGroup => SortsByAlias && Aliases.Count > 0;
}

public enum MailboxConnection
{
    Connected,
    CannotConnect,
}

public sealed record MailServer(string Provider, string Host, int Port, int TrashDays = 30);

public sealed record MailAlias(string Id, string Address, string? GivenName = null);
