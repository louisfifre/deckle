namespace Deckle.Mail.Hub;

public sealed partial class TriageSession
{
    private bool _anytypeNoticeDismissed;

    public IReadOnlyList<MailProblem> Problems
    {
        get
        {
            var problems = new List<MailProblem>();
            foreach (Mailbox mailbox in _mailboxes)
            {
                if (mailbox.Connection != MailboxConnection.CannotConnect) continue;
                int waiting = _rows.Count(r => r.IsTreated
                    && string.Equals(r.Subject.MailboxId, mailbox.Id, StringComparison.Ordinal));
                problems.Add(new MailProblem(MailProblemKind.MailboxCannotConnect, mailbox.Id, waiting));
            }
            if (!IsAnytypeConnected && !_anytypeNoticeDismissed)
                problems.Add(new MailProblem(MailProblemKind.AnytypeNotConnected, null, 0));
            return problems;
        }
    }

    public void DismissAnytypeNotice()
    {
        if (_anytypeNoticeDismissed) return;
        _anytypeNoticeDismissed = true;
        Raise(SessionChange.Problems);
    }
}

public sealed record MailProblem(MailProblemKind Kind, string? MailboxId, int WaitingGestures)
{
    public bool CanBeDismissed => Kind == MailProblemKind.AnytypeNotConnected;
}

public enum MailProblemKind
{
    MailboxCannotConnect,
    AnytypeNotConnected,
}
