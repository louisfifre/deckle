namespace Deckle.Mail;

public sealed record SortingRecord(
    string MailId,
    string SubjectId,
    string Sentence,
    SetAsideReason Reason,
    MailSender Sender,
    DateTimeOffset At)
{
    public bool Undone { get; init; }
}
