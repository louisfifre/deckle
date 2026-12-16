namespace Deckle.Mail.Hub;

public static class MailNames
{
    public static string Mailbox(Mailbox mailbox)
        => string.IsNullOrWhiteSpace(mailbox.GivenName) ? mailbox.Address : mailbox.GivenName.Trim();

    public static string Alias(MailAlias alias, bool namesFromAddress)
    {
        if (!string.IsNullOrWhiteSpace(alias.GivenName)) return alias.GivenName.Trim();
        return namesFromAddress ? Capitalize(LocalPart(alias.Address)) : alias.Address;
    }

    public static string Initial(string label)
    {
        foreach (char c in label)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
        return "?";
    }

    public static string LocalPart(string address)
    {
        int at = address.IndexOf('@');
        return at > 0 ? address[..at] : address;
    }

    private static string Capitalize(string word)
        => word.Length == 0 ? word : char.ToUpperInvariant(word[0]) + word[1..];
}
