namespace Deckle.Mail.Hub;

public static class TaskDays
{
    public const int LeadDays = 2;

    public static DateOnly? Propose(DateOnly? deadline, DateOnly today)
    {
        if (deadline is not { } day) return null;
        DateOnly lead = day.AddDays(-LeadDays);
        return lead < today ? today : lead;
    }

    public static IReadOnlyList<TaskDayChoice> Menu(DateOnly? proposed, DateOnly today)
    {
        DateOnly tomorrow = today.AddDays(1);
        var choices = new List<TaskDayChoice>();
        if (proposed is { } own && own != today && own != tomorrow)
            choices.Add(new TaskDayChoice(TaskDayChoiceKind.Proposed, own, IsSelected: true));
        choices.Add(new TaskDayChoice(TaskDayChoiceKind.Today, today, IsSelected: proposed == today));
        choices.Add(new TaskDayChoice(TaskDayChoiceKind.Tomorrow, tomorrow, IsSelected: proposed == tomorrow));
        choices.Add(new TaskDayChoice(TaskDayChoiceKind.PickADay, null, IsSelected: false));
        choices.Add(new TaskDayChoice(TaskDayChoiceKind.NoDay, null, IsSelected: false));
        return choices;
    }
}

public enum TaskDayChoiceKind
{
    Proposed,
    Today,
    Tomorrow,
    PickADay,
    NoDay,
}

public sealed record TaskDayChoice(TaskDayChoiceKind Kind, DateOnly? Day, bool IsSelected);
