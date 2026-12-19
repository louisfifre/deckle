namespace Deckle.Mail;

public sealed record MailScope
{
    private MailScope(string? mailboxId, string? aliasAddress)
    {
        MailboxId = mailboxId;
        AliasAddress = aliasAddress;
    }

    public string? MailboxId { get; }

    public string? AliasAddress { get; }

    public static MailScope All { get; } = new(null, null);

    public static MailScope Mailbox(string mailboxId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mailboxId);
        return new MailScope(mailboxId, null);
    }

    public static MailScope Alias(string mailboxId, string aliasAddress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mailboxId);
        ArgumentException.ThrowIfNullOrWhiteSpace(aliasAddress);
        return new MailScope(mailboxId, aliasAddress);
    }

    public bool Contains(Subject subject) => subject.Mails.Exists(Contains);

    private bool Contains(Mail mail) =>
        (MailboxId is null || mail.MailboxId == MailboxId)
        && (AliasAddress is null || string.Equals(mail.DeliveredTo, AliasAddress, StringComparison.OrdinalIgnoreCase));
}
