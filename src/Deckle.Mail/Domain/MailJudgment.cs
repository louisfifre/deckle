using System.Collections.Immutable;

namespace Deckle.Mail;

public sealed record MailJudgment
{
    private MailJudgment(MailPlace place, string? sentence)
    {
        Place = place;
        Sentence = sentence;
    }

    public MailPlace Place { get; }

    public string? Sentence { get; }

    public Deadline? Deadline { get; private init; }

    public SetAsideReason? SetAsideReason { get; private init; }

    public bool Doubtful { get; private init; }

    public bool RepeatsRequest { get; private init; }

    public UnreadableReason? Unreadable { get; private init; }

    public IReadOnlyList<string> MatterNumbers { get; init => field = value.ToImmutableArray(); } = ImmutableArray<string>.Empty;

    public static MailJudgment Asks(string sentence, Deadline? deadline = null) =>
        new(MailPlace.Triage, Required(sentence)) { Deadline = deadline };

    public static MailJudgment AsksWithin(string sentence, Deadline slotStart, Deadline slotEnd)
    {
        ArgumentNullException.ThrowIfNull(slotStart);
        ArgumentNullException.ThrowIfNull(slotEnd);
        return Asks(sentence, slotEnd);
    }

    public static MailJudgment RepeatsEarlierRequest(string sentence) =>
        new(MailPlace.Triage, Required(sentence)) { RepeatsRequest = true };

    public static MailJudgment Informs(string sentence) =>
        new(MailPlace.Information, Required(sentence));

    public static MailJudgment SetAside(SetAsideReason reason, string sentence, bool doubtful = false) =>
        new(MailPlace.SetAside, Required(sentence)) { SetAsideReason = reason, Doubtful = doubtful };

    public static MailJudgment CouldNotRead(UnreadableReason reason) =>
        new(MailPlace.Triage, sentence: null) { Unreadable = reason };

    private static string Required(string sentence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sentence);
        return sentence;
    }
}
