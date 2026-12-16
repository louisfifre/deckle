using System.Collections.Immutable;

namespace Deckle.Mail;

public sealed partial record TriageState
{
    public TriageChange Sort(Mail mail, MailJudgment judgment, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(mail);
        ArgumentNullException.ThrowIfNull(judgment);

        if (Subjects.Values.Any(subject => subject.Mails.Exists(known => known.Id == mail.Id)))
        {
            return TriageChange.Unchanged(this);
        }

        var (place, reason) = MailPlacement.Place(mail, judgment, Corrections);
        var joined = SubjectJoining.FindOpenSubject(Subjects.Values, mail, judgment);
        var subject = joined is null
            ? StartSubject(mail, judgment, place, reason)
            : Resort(joined, mail, judgment, place, reason);

        var next = WithSubject(subject);
        if (place == MailPlace.SetAside)
        {
            next = next with
            {
                SortingRecords = SortingRecords.Add(
                    new SortingRecord(mail.Id, subject.Id, subject.Sentence, reason!.Value, mail.From, now)),
            };
        }

        return new TriageChange(next, []);
    }

    private static Subject StartSubject(Mail mail, MailJudgment judgment, MailPlace place, SetAsideReason? reason) =>
        new()
        {
            Id = mail.Id,
            Mails = [mail],
            Place = place,
            SetAsideReason = reason,
            Sentence = SentenceOf(mail, judgment),
            SentenceMail = mail,
            Deadline = judgment.Deadline,
            Unreadable = judgment.Unreadable,
            MatterNumbers = judgment.MatterNumbers.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase),
        };

    private static Subject Resort(Subject subject, Mail mail, MailJudgment judgment, MailPlace place, SetAsideReason? reason)
    {
        var keepsRequest = judgment.RepeatsRequest && subject.Place == MailPlace.Triage;

        return subject with
        {
            Mails = subject.Mails.Add(mail),
            Place = place,
            SetAsideReason = reason,
            Sentence = keepsRequest ? subject.Sentence : SentenceOf(mail, judgment),
            SentenceMail = keepsRequest ? subject.SentenceMail : mail,
            Deadline = keepsRequest ? subject.Deadline : judgment.Deadline,
            Unreadable = judgment.Unreadable,
            MatterNumbers = subject.MatterNumbers.Union(judgment.MatterNumbers),
        };
    }

    private static string SentenceOf(Mail mail, MailJudgment judgment) => judgment.Sentence ?? mail.SubjectLine;
}
