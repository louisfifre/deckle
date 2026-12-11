namespace Deckle.Mail;

public static class MailboxNaming
{
    public static string NameOf(Mailbox mailbox)
    {
        ArgumentNullException.ThrowIfNull(mailbox);
        return string.IsNullOrWhiteSpace(mailbox.Name) ? mailbox.Address : mailbox.Name.Trim();
    }

    public static string NameOf(Mailbox mailbox, MailAlias alias)
    {
        ArgumentNullException.ThrowIfNull(mailbox);
        ArgumentNullException.ThrowIfNull(alias);
        if (!string.IsNullOrWhiteSpace(alias.Name))
        {
            return alias.Name.Trim();
        }

        var at = alias.Address.LastIndexOf('@');
        var localPart = at > 0 ? alias.Address[..at] : alias.Address;
        return mailbox.CapitalizesAliasNames && localPart.Length > 0
            ? char.ToUpperInvariant(localPart[0]) + localPart[1..]
            : localPart;
    }

    public static string InboxName => MailWording.Inbox;
}
