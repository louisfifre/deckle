namespace Deckle.Mail.Hub;

public static class TriageOrder
{
    public static IReadOnlyList<MailSubject> Sort(IEnumerable<MailSubject> subjects)
        => subjects
            .OrderBy(s => s.Deadline is null ? 1 : 0)
            .ThenBy(s => s.Deadline ?? DateOnly.MaxValue)
            .ThenBy(s => s.FirstReceived)
            .ThenBy(s => s.Id, StringComparer.Ordinal)
            .ToList();
}
