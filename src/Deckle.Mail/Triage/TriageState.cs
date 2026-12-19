using System.Collections.Immutable;

namespace Deckle.Mail;

public sealed partial record TriageState
{
    public static TriageState Empty { get; } = new();

    public TriageOptions Options { get; init; } = new();

    public ImmutableDictionary<string, Subject> Subjects { get; init; } =
        ImmutableDictionary.Create<string, Subject>(StringComparer.Ordinal);

    public ImmutableList<Treatment> Treatments { get; init; } = [];

    public ImmutableList<SortingRecord> SortingRecords { get; init; } = [];

    public ImmutableHashSet<SortingCorrection> Corrections { get; init; } = [];

    public ImmutableHashSet<MailTarget> UnreachableTargets { get; init; } = [];

    public ImmutableList<MailIntent> HeldIntents { get; init; } = [];

    private int LastGestureId { get; init; }

    private int LastTreatmentId { get; init; }

    public TreatmentResult ResultOf(Treatment treatment)
    {
        ArgumentNullException.ThrowIfNull(treatment);
        return new TreatmentResult(
            treatment.Kind,
            treatment.TaskDay,
            HeldIntents.Exists(intent => intent.TreatmentId == treatment.Id));
    }

    public Treatment? LiveTreatmentOf(string subjectId) =>
        Treatments.FindLast(treatment => treatment.SubjectId == subjectId && !treatment.Undone);

    private TriageState WithSubject(Subject subject) =>
        this with { Subjects = Subjects.SetItem(subject.Id, subject) };

    private TriageState WithTreatment(Treatment treatment) =>
        this with { Treatments = Treatments.Replace(Treatments.Single(t => t.Id == treatment.Id), treatment) };

    private bool IsGuarded(Subject subject, DateTimeOffset now) =>
        subject.ChangedAt is { } changedAt && now - changedAt < Options.ClickGuard;
}
