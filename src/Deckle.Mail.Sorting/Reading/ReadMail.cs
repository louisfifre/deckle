namespace Deckle.Mail.Sorting.Reading;

/// <summary>One raw mail, read: the facts the core takes as given, and the text a model will read.</summary>
/// <param name="Envelope">The envelope facts for the core.</param>
/// <param name="Text">The plain text of the body; for an HTML-only mail the visible text; empty when encrypted.</param>
public sealed record ReadMail(Mail Envelope, string Text)
{
    /// <summary>Why no model can read it (encrypted, or only images), or null when it can be read.</summary>
    public UnreadableReason? Unreadable { get; init; }

    /// <summary>True when the mail carries a List-Unsubscribe header: bulk mail, a hint for the model.</summary>
    public bool BulkHeaders { get; init; }

    /// <summary>True when an Auto-Submitted header says a machine sent it (anything but "no").</summary>
    public bool AutoReply { get; init; }

    /// <summary>The To addresses as written, so a model can tell whom a request is addressed to.</summary>
    public IReadOnlyList<string> To { get; init; } = [];

    /// <summary>The Cc addresses as written: an owner only in copy is not the one asked.</summary>
    public IReadOnlyList<string> Cc { get; init; } = [];
}
