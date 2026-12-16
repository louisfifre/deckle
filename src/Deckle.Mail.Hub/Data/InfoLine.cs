namespace Deckle.Mail.Hub;

public sealed record InfoLine(
    string Id,
    string MailboxId,
    string? AliasId,
    string Sentence,
    string Language,
    string Sender);
