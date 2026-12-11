namespace Deckle.Mail;

public sealed partial record TriageState
{
    public TriageChange TargetUnreachable(MailTarget target) =>
        new(this with { UnreachableTargets = UnreachableTargets.Add(target) }, []);

    public TriageChange TargetReachable(MailTarget target)
    {
        var released = HeldIntents.FindAll(intent => intent.Target == target);
        var next = this with
        {
            UnreachableTargets = UnreachableTargets.Remove(target),
            HeldIntents = HeldIntents.RemoveAll(intent => intent.Target == target),
        };
        return new TriageChange(next, released);
    }

    public TriageChange ReportUndelivered(MailIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        var next = this with { UnreachableTargets = UnreachableTargets.Add(intent.Target) };
        if (IsStillWanted(intent))
        {
            next = next with { HeldIntents = HeldIntents.Add(intent) };
        }

        return new TriageChange(next, []);
    }

    private bool IsStillWanted(MailIntent intent)
    {
        if (intent.SubjectActedOn is null || !Subjects.TryGetValue(intent.SubjectActedOn, out var subject))
        {
            return true;
        }

        var live = LiveTreatmentOf(subject.Id);
        return intent switch
        {
            MoveToTrash => subject.Stage != SubjectStage.Open,
            RestoreFromTrash => subject.Stage == SubjectStage.Open,
            CreateTask => live is not null && live.Id == intent.TreatmentId,

            RemoveTask => live is not { Kind: TreatmentKind.Task },
            _ => true,
        };
    }

    private TriageChange Deliver(IEnumerable<MailIntent> intents)
    {
        var sent = new List<MailIntent>();
        var held = HeldIntents;
        foreach (var intent in intents)
        {
            if (UnreachableTargets.Contains(intent.Target))
            {
                held = held.Add(intent);
            }
            else
            {
                sent.Add(intent);
            }
        }

        return new TriageChange(this with { HeldIntents = held }, sent);
    }

    private static IEnumerable<MoveToTrash> TrashIntents(Subject subject, int? treatmentId) =>
        subject.Mails
            .GroupBy(mail => mail.MailboxId, StringComparer.Ordinal)
            .Select(group => new MoveToTrash(group.Key, [.. group.Select(mail => mail.Id)])
            {
                TreatmentId = treatmentId,
                SubjectActedOn = subject.Id,
            });

    private static IEnumerable<RestoreFromTrash> RestoreIntents(Subject subject, int? treatmentId) =>
        TrashIntents(subject, treatmentId).Select(trash => new RestoreFromTrash(trash.MailboxId, trash.MailIds)
        {
            TreatmentId = treatmentId,
            SubjectActedOn = subject.Id,
        });
}
