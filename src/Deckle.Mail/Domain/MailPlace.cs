namespace Deckle.Mail;

public enum MailPlace
{
    Triage,

    Information,

    SetAside,
}

public enum SetAsideReason
{
    Newsletter,
    Promotion,
    Receipt,
    NoActionNeeded,
}

public enum UnreadableReason
{
    ImagesOnly,
    Encrypted,
}
