namespace Deckle.Mail.Hub;

public sealed partial class TriageSession
{
    public static readonly TimeSpan ClickGuard = TimeSpan.FromMilliseconds(500);

    private readonly IMailHubSource _source;
    private readonly TimeProvider _clock;
    private readonly List<Mailbox> _mailboxes;
    private readonly Dictionary<string, MailSubject> _subjects;
    private readonly List<TriageRow> _rows;
    private readonly List<InfoLine> _infos;
    private readonly List<ActivityEntry> _activity;

    public TriageSession(IMailHubSource source, TimeProvider? clock = null)
    {
        _source = source;
        _clock = clock ?? TimeProvider.System;

        MailHubSnapshot snapshot = source.Load();
        Today = snapshot.Today;
        IsAnytypeConnected = snapshot.IsAnytypeConnected;
        _mailboxes = [.. snapshot.Mailboxes];
        _subjects = snapshot.Subjects.ToDictionary(s => s.Id, StringComparer.Ordinal);
        _rows = [.. TriageOrder.Sort(snapshot.Subjects.Where(s => s.Place == SubjectPlace.Waiting))
            .Select(s => new TriageRow(s))];
        _infos = [.. snapshot.InfoLines];
        _activity = [.. snapshot.Activity.OrderByDescending(a => a.At)];
    }

    public event Action<SessionChange>? Changed;

    public DateOnly Today { get; }

    public bool IsAnytypeConnected { get; }

    public IReadOnlyList<Mailbox> Mailboxes => _mailboxes;

    public IReadOnlyList<TriageRow> Rows => _rows;

    public IReadOnlyList<InfoLine> InfoLines => _infos;

    public IReadOnlyList<ActivityEntry> Activity => _activity;

    public IEnumerable<MailSubject> AllSubjects => _subjects.Values;

    public bool HasActivity => _activity.Count > 0;

    public bool HasMailbox => _mailboxes.Count > 0;

    public Mailbox? FindMailbox(string? id)
        => id is null ? null : _mailboxes.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));

    public MailSubject? FindSubject(string? id)
        => id is not null && _subjects.TryGetValue(id, out MailSubject? subject) ? subject : null;

    public TriageRow? FindRow(string? subjectId)
        => subjectId is null ? null : _rows.FirstOrDefault(r => string.Equals(r.Id, subjectId, StringComparison.Ordinal));

    public IEnumerable<TriageRow> RowsIn(MailFilter filter)
        => _rows.Where(r => filter.Includes(r.Subject.MailboxId, r.Subject.AliasId));

    public IEnumerable<InfoLine> InfoLinesIn(MailFilter filter)
        => _infos.Where(i => filter.Includes(i.MailboxId, i.AliasId));

    public int WaitingCount(MailFilter filter) => RowsIn(filter).Count(r => !r.IsTreated);

    public int SetAsideCount(MailFilter filter)
        => _activity.Count(a => AwaitsTheTrash(a, filter) && !_setAsideSeen.Contains(a.Id));

    private static bool AwaitsTheTrash(ActivityEntry a, MailFilter filter)
        => a.Part == ActivityPart.ByDeckle && a.AwaitsEndOfDay && !a.Undone
           && filter.Includes(a.MailboxId, a.AliasId);

    private readonly HashSet<string> _setAsideSeen = new(StringComparer.Ordinal);

    public bool IsEveryRowTreated(MailFilter filter)
    {
        bool any = false;
        foreach (TriageRow row in RowsIn(filter))
        {
            if (!row.IsTreated) return false;
            any = true;
        }
        return any;
    }

    public bool WaitsForMailbox(TriageRow row)
        => row.IsTreated && FindMailbox(row.Subject.MailboxId)?.Connection == MailboxConnection.CannotConnect;

    private DateTimeOffset Now => _clock.GetUtcNow();

    private DateTimeOffset Stamp()
    {
        DateTimeOffset local = _clock.GetLocalNow();
        return new DateTimeOffset(Today.ToDateTime(TimeOnly.FromDateTime(local.DateTime)), local.Offset);
    }

    private void Raise(SessionChange change) => Changed?.Invoke(change);
}

[Flags]
public enum SessionChange
{
    None = 0,
    Rows = 1,
    InfoLines = 2,
    Activity = 4,
    Mailboxes = 8,
    Problems = 16,
}
