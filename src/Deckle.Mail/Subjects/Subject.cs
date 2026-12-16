using System.Collections.Immutable;

namespace Deckle.Mail;

public enum SubjectStage
{
    Open,

    Treated,

    Closed,
}

public sealed record Subject
{
    public required string Id { get; init; }

    public required ImmutableList<Mail> Mails { get; init; }

    public required MailPlace Place { get; init; }

    public SetAsideReason? SetAsideReason { get; init; }

    public required string Sentence { get; init; }

    public required Mail SentenceMail { get; init; }

    public Deadline? Deadline { get; init; }

    public UnreadableReason? Unreadable { get; init; }

    public SubjectStage Stage { get; init; } = SubjectStage.Open;

    internal ImmutableHashSet<string> MatterNumbers { get; init; } = ImmutableHashSet.Create<string>(StringComparer.OrdinalIgnoreCase);

    internal DateTimeOffset? ChangedAt { get; init; }

    public Mail Latest => Mails[^1];

    public DateTimeOffset Since => Mails[0].ReceivedAt;

    public bool SenderVerified => Latest.SenderVerified;

    public string ShownSender =>
        SenderVerified && !string.IsNullOrWhiteSpace(Latest.From.Name) ? Latest.From.Name : Latest.From.Address;

    public bool HasAttachment => Mails.Exists(mail => mail.HasAttachment);

    public bool OffersTask => SenderVerified;
}
