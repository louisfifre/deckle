namespace Deckle.Mail;

public enum TreatmentKind
{
    Task,

    Trash,

    Dismissal,
}

public sealed record Treatment(
    int Id,
    int GestureId,
    string SubjectId,
    TreatmentKind Kind,
    DateOnly? TaskDay,
    DateTimeOffset At)
{
    public bool Undone { get; init; }
}

public sealed record TreatmentResult(TreatmentKind Kind, DateOnly? TaskDay, bool Waiting);
