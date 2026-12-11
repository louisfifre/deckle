using System.Collections.Immutable;

namespace Deckle.Mail;

public readonly record struct MailTarget
{
    private MailTarget(string? mailboxId) => MailboxId = mailboxId;

    public string? MailboxId { get; }

    public bool IsAnytype => MailboxId is null;

    public static MailTarget Anytype => default;

    public static MailTarget Mailbox(string mailboxId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mailboxId);
        return new MailTarget(mailboxId);
    }
}

public abstract record MailIntent
{
    public abstract MailTarget Target { get; }

    internal int? TreatmentId { get; init; }

    internal string? SubjectActedOn { get; init; }
}

public sealed record MoveToTrash(string MailboxId, IReadOnlyList<string> MailIds) : MailIntent
{
    public IReadOnlyList<string> MailIds { get; init => field = value.ToImmutableArray(); } = MailIds.ToImmutableArray();

    public override MailTarget Target => MailTarget.Mailbox(MailboxId);
}

public sealed record RestoreFromTrash(string MailboxId, IReadOnlyList<string> MailIds) : MailIntent
{
    public IReadOnlyList<string> MailIds { get; init => field = value.ToImmutableArray(); } = MailIds.ToImmutableArray();

    public override MailTarget Target => MailTarget.Mailbox(MailboxId);
}

public sealed record CreateTask(string SubjectId, string Sentence, MailSender Sender, string MailId, DateOnly? Day) : MailIntent
{
    public override MailTarget Target => MailTarget.Anytype;
}

public sealed record RemoveTask(string SubjectId) : MailIntent
{
    public override MailTarget Target => MailTarget.Anytype;
}
