namespace Deckle.Mail.Sorting.Reading;

public sealed record ReadMail(Mail Envelope, string Text)
{
    public UnreadableReason? Unreadable { get; init; }

    public bool BulkHeaders { get; init; }

    public bool AutoReply { get; init; }

    public IReadOnlyList<string> To { get; init; } = [];

    public IReadOnlyList<string> Cc { get; init; } = [];
}
