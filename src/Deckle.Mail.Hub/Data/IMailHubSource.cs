namespace Deckle.Mail.Hub;

public interface IMailHubSource
{
    MailHubSnapshot Load();

    void Apply(MailGesture gesture);
}

public sealed record MailHubSnapshot(
    DateOnly Today,
    bool IsAnytypeConnected,
    IReadOnlyList<Mailbox> Mailboxes,
    IReadOnlyList<MailSubject> Subjects,
    IReadOnlyList<InfoLine> InfoLines,
    IReadOnlyList<ActivityEntry> Activity);

public sealed record MailGesture(MailGestureKind Kind, string? TargetId = null, DateOnly? Day = null);

public enum MailGestureKind
{
    AddTask,
    MoveToTrash,
    UndoGesture,
    DismissInfo,
    BringBack,
    EndDay,
}
