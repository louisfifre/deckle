namespace Deckle.Mail.Hub;

public sealed record ActivityEntry(
    string Id,
    ActivityPart Part,
    DateTimeOffset At,
    string SubjectId,
    string MailboxId,
    string? AliasId,
    string Sentence,
    string Language,
    GestureResult? Gesture,
    SetAsideReason? Reason,
    bool Undone = false,
    bool AwaitsEndOfDay = false);

public enum ActivityPart
{
    ByYou,
    ByDeckle,
}

public enum SetAsideReason
{
    Newsletter,
    Promotion,
    Receipt,
    NoActionNeeded,
}

public sealed record GestureResult(GestureKind Kind, DateOnly? TaskDay = null)
{
    public static GestureResult Trash { get; } = new(GestureKind.Trash);

    public static GestureResult Task(DateOnly? day) => new(GestureKind.Task, day);
}

public enum GestureKind
{
    Task,
    Trash,
}
