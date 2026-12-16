namespace Deckle.Mail.Hub;

public sealed record MailDestination(
    MailPage Page,
    string? MailboxId = null,
    string? AliasId = null,
    string? SubjectId = null,
    ActivityPart Part = ActivityPart.ByYou)
{
    public static MailDestination Triage { get; } = new(MailPage.Triage);

    public static MailDestination Settings { get; } = new(MailPage.Settings);

    public static MailDestination AddMailbox { get; } = new(MailPage.AddMailbox);

    public static MailDestination Activity(ActivityPart part = ActivityPart.ByYou) => new(MailPage.Activity, Part: part);

    public static MailDestination Mailbox(string mailboxId) => new(MailPage.Mailbox, mailboxId);

    public static MailDestination Alias(string mailboxId, string aliasId) => new(MailPage.Alias, mailboxId, aliasId);

    public static MailDestination Subject(string subjectId) => new(MailPage.Subject, SubjectId: subjectId);

    public static MailDestination MailboxSettings(string mailboxId) => new(MailPage.MailboxSettings, mailboxId);

    public MailFilter? Filter => Page switch
    {
        MailPage.Triage => MailFilter.All,
        MailPage.Mailbox when MailboxId is not null => MailFilter.Mailbox(MailboxId),
        MailPage.Alias when MailboxId is not null && AliasId is not null => MailFilter.Alias(MailboxId, AliasId),
        _ => null,
    };
}

public enum MailPage
{
    Triage,
    Mailbox,
    Alias,
    Subject,
    Activity,
    Settings,
    MailboxSettings,
    AddMailbox,
}
