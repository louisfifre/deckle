namespace Deckle.Mail.Hub;

public sealed class TriageRow
{
    internal TriageRow(MailSubject subject) => Subject = subject;

    public MailSubject Subject { get; internal set; }

    public string Id => Subject.Id;

    public GestureResult? Result { get; internal set; }

    public bool IsTreated => Result is not null;

    internal DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.MinValue;

    internal string? ActivityId { get; set; }
}
