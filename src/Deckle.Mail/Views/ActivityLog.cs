namespace Deckle.Mail;

public sealed record PersonActivityLine(
    int TreatmentId,
    string SubjectId,
    DateTimeOffset At,
    string Sentence,
    TreatmentResult Result,
    bool BackInTriage);

public sealed record SortingActivityLine(
    string MailId,
    string SubjectId,
    DateTimeOffset At,
    string Sentence,
    SetAsideReason Reason,
    bool BackInTriage);

public sealed record ActivityDay<TLine>(DateOnly Day, IReadOnlyList<TLine> Lines);

public static class ActivityLog
{
    public static bool IsEmpty(TriageState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Treatments.IsEmpty && state.SortingRecords.IsEmpty;
    }

    public static IReadOnlyList<ActivityDay<PersonActivityLine>> ByPerson(TriageState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var lines = state.Treatments.Select(treatment => new PersonActivityLine(
            treatment.Id,
            treatment.SubjectId,
            treatment.At,
            state.Subjects[treatment.SubjectId].Sentence,
            state.ResultOf(treatment),
            treatment.Undone));
        return ByDay(lines, line => line.At);
    }

    public static IReadOnlyList<ActivityDay<SortingActivityLine>> BySorting(TriageState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var lines = state.SortingRecords.Select(record => new SortingActivityLine(
            record.MailId,
            record.SubjectId,
            record.At,
            record.Sentence,
            record.Reason,
            record.Undone));
        return ByDay(lines, line => line.At);
    }

    private static List<ActivityDay<TLine>> ByDay<TLine>(IEnumerable<TLine> lines, Func<TLine, DateTimeOffset> at) =>
        [.. lines
            .Select((line, made) => (Line: line, Made: made))
            .GroupBy(entry => MailCalendar.DayOf(at(entry.Line)))
            .OrderByDescending(day => day.Key)
            .Select(day => new ActivityDay<TLine>(
                day.Key,
                [.. day.OrderByDescending(entry => at(entry.Line)).ThenByDescending(entry => entry.Made).Select(entry => entry.Line)]))];
}
