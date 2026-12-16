using System.Collections.Immutable;

namespace Deckle.Mail;

public sealed record Mail(
    string Id,
    string MailboxId,
    string DeliveredTo,
    MailSender From,
    DateTimeOffset ReceivedAt,
    string SubjectLine)
{
    public string? InReplyTo { get; init; }

    public IReadOnlyList<string> References { get; init => field = value.ToImmutableArray(); } = ImmutableArray<string>.Empty;

    public bool HasAttachment { get; init; }

    public bool SenderVerified { get; init; } = true;

    internal IEnumerable<string> ThreadIds
    {
        get
        {
            yield return Id;
            if (InReplyTo is not null)
            {
                yield return InReplyTo;
            }

            foreach (var reference in References)
            {
                yield return reference;
            }
        }
    }
}

public sealed record MailSender(string Address, string? Name = null);
