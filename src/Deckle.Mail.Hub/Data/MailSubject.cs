namespace Deckle.Mail.Hub;

public sealed record MailSubject(
    string Id,
    string MailboxId,
    string? AliasId,
    string Sentence,
    string Language,
    DateOnly? Deadline,
    IReadOnlyList<SubjectMail> Mails,
    SubjectPlace Place,
    SubjectMark Mark = SubjectMark.None)
{
    public bool HasAttachment => Mails.Any(m => m.Attachments.Count > 0);

    public DateTimeOffset FirstReceived => Mails.Count == 0 ? DateTimeOffset.MinValue : Mails.Min(m => m.Received);

    public SubjectMail Latest => Mails[0];

    public bool CanBecomeTask => Mark != SubjectMark.SenderNotVerified;
}

public enum SubjectPlace
{
    Waiting,
    Treated,
    SetAside,
}

public enum SubjectMark
{
    None,
    Unreadable,
    SenderNotVerified,
}

public sealed record SubjectMail(
    string Id,
    string SenderName,
    string SenderAddress,
    bool IsFromYou,
    DateTimeOffset Received,
    string Summary,
    IReadOnlyList<string> Body,
    IReadOnlyList<MailAttachment> Attachments);

public sealed record MailAttachment(string Name, string Kind, long SizeBytes);
