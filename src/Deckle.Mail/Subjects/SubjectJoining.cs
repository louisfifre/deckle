namespace Deckle.Mail;

internal static class SubjectJoining
{
    public static Subject? FindOpenSubject(IEnumerable<Subject> subjects, Mail mail, MailJudgment judgment)
    {
        var threadIds = mail.ThreadIds.ToHashSet(StringComparer.Ordinal);
        var numbers = judgment.MatterNumbers.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return subjects
            .Where(subject => subject.Stage == SubjectStage.Open)
            .Where(subject => SharesThread(subject, threadIds) || subject.MatterNumbers.Overlaps(numbers))
            .OrderBy(subject => subject.Since)
            .ThenBy(subject => subject.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static bool SharesThread(Subject subject, HashSet<string> threadIds) =>
        subject.Mails.Exists(known => known.ThreadIds.Any(threadIds.Contains));
}
