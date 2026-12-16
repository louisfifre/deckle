namespace Deckle.Mail;

public sealed record TriageRow(
    string SubjectId,
    string Sentence,
    bool HasAttachment,
    UnreadableReason? Unreadable,
    bool SenderVerified,
    bool CanAddTask,
    DateOnly? ProposedDay,
    TreatmentResult? Result);

public sealed record InformationLine(string SubjectId, string Sentence, string Sender);

public static class TriageList
{
    public static IReadOnlyList<TriageRow> Rows(TriageState state, MailScope scope, DateTimeOffset now, bool tasksAvailable)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(scope);
        var today = MailCalendar.Today(now);

        return state.Subjects.Values
            .Where(subject => subject.Place == MailPlace.Triage && subject.Stage != SubjectStage.Closed && scope.Contains(subject))
            .OrderBy(subject => subject.Deadline is null)
            .ThenBy(subject => subject.Deadline)
            .ThenBy(subject => subject.Since)
            .ThenBy(subject => subject.Id, StringComparer.Ordinal)
            .Select(subject => new TriageRow(
                subject.Id,
                subject.Sentence,
                subject.HasAttachment,
                subject.Unreadable,
                subject.SenderVerified,
                subject.OffersTask && tasksAvailable,
                TaskDayProposal.For(subject.Deadline, today),
                ResultOf(state, subject)))
            .ToList();
    }

    public static IReadOnlyList<InformationLine> InformationLines(TriageState state, MailScope scope)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(scope);

        return state.Subjects.Values
            .Where(subject => subject.Place == MailPlace.Information && subject.Stage == SubjectStage.Open && scope.Contains(subject))
            .OrderBy(subject => subject.Since)
            .ThenBy(subject => subject.Id, StringComparer.Ordinal)
            .Select(subject => new InformationLine(subject.Id, subject.Sentence, subject.ShownSender))
            .ToList();
    }

    public static int SetAsideCount(TriageState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.SortingRecords.Count(record =>
            !record.Undone
            && state.Subjects[record.SubjectId] is { Place: MailPlace.SetAside, Stage: SubjectStage.Open });
    }

    private static TreatmentResult? ResultOf(TriageState state, Subject subject) =>
        subject.Stage == SubjectStage.Treated && state.LiveTreatmentOf(subject.Id) is { } treatment
            ? state.ResultOf(treatment)
            : null;
}
