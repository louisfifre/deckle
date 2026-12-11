namespace Deckle.Mail;

public sealed partial record TriageState
{
    public TriageChange UndoSorting(string mailId, DateTimeOffset now)
    {
        var record = SortingRecords.FindLast(line => line.MailId == mailId && !line.Undone);
        if (record is null || !Subjects.TryGetValue(record.SubjectId, out var subject))
        {
            return TriageChange.Unchanged(this);
        }

        var next = this with
        {
            SortingRecords = SortingRecords.ConvertAll(line =>
                line.SubjectId == subject.Id && !line.Undone ? line with { Undone = true } : line),
            Corrections = Corrections.Add(SortingCorrection.For(record.Sender.Address, record.Reason)),
        };

        var intents = new List<MailIntent>();
        if (next.LiveTreatmentOf(subject.Id) is { } treatment)
        {
            var undone = next.UndoTreatments([treatment], now);
            next = undone.State;
            intents.AddRange(undone.Intents);
        }
        else if (subject.Stage == SubjectStage.Closed)
        {
            var restored = next.Deliver(RestoreIntents(subject, treatmentId: null));
            next = restored.State;
            intents.AddRange(restored.Intents);
        }

        next = next.WithSubject(next.Subjects[subject.Id] with
        {
            Place = MailPlace.Triage,
            SetAsideReason = null,
            Stage = SubjectStage.Open,
            ChangedAt = now,
        });
        return new TriageChange(next, intents);
    }
}
