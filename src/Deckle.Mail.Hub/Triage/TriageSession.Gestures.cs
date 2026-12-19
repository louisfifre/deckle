namespace Deckle.Mail.Hub;

public enum TrashOutcome
{
    Declined,
    NotApplied,
    Applied,
}

public sealed partial class TriageSession
{
    private readonly List<string> _undoable = [];

    public bool IsTrashNoticeAccepted { get; private set; }

    public void AcceptTrashNotice() => IsTrashNoticeAccepted = true;

    public bool AddTask(string subjectId, DateOnly? day)
    {
        if (!IsAnytypeConnected) return false;
        TriageRow? row = FindRow(subjectId);
        if (row is null || row.IsTreated || !row.Subject.CanBecomeTask) return false;

        Treat(row, GestureResult.Task(day));
        _source.Apply(new MailGesture(MailGestureKind.AddTask, subjectId, day));
        return true;
    }

    public async Task<TrashOutcome> MoveToTrashAsync(string subjectId, Func<Task<bool>> askNotice)
    {
        if (!IsTrashNoticeAccepted)
        {
            if (!await askNotice()) return TrashOutcome.Declined;
            AcceptTrashNotice();
        }
        return MoveToTrash(subjectId) ? TrashOutcome.Applied : TrashOutcome.NotApplied;
    }

    public bool MoveToTrash(string subjectId)
    {
        TriageRow? row = FindRow(subjectId);
        if (row is null || row.IsTreated) return false;

        Treat(row, GestureResult.Trash);
        _source.Apply(new MailGesture(MailGestureKind.MoveToTrash, subjectId));
        return true;
    }

    public bool Undo(string subjectId)
    {
        TriageRow? row = FindRow(subjectId);
        if (row is null || !row.IsTreated) return false;

        row.Result = null;
        row.ChangedAt = Now;
        if (row.ActivityId is { } activityId)
            _activity.RemoveAll(a => string.Equals(a.Id, activityId, StringComparison.Ordinal));
        row.ActivityId = null;
        _undoable.Remove(subjectId);
        _source.Apply(new MailGesture(MailGestureKind.UndoGesture, subjectId));
        Raise(SessionChange.Rows | SessionChange.Activity);
        return true;
    }

    public bool UndoLast()
    {
        for (int i = _undoable.Count - 1; i >= 0; i--)
        {
            if (FindRow(_undoable[i]) is { IsTreated: true } row)
                return Undo(row.Id);
            _undoable.RemoveAt(i);
        }
        return false;
    }

    public bool RemoveTreatedRow(string subjectId)
    {
        TriageRow? row = FindRow(subjectId);
        if (row is null || !row.IsTreated) return false;

        _rows.Remove(row);
        _undoable.Remove(subjectId);
        Raise(SessionChange.Rows);
        return true;
    }

    public bool AcceptsClick(string subjectId)
        => FindRow(subjectId) is not { } row || Now - row.ChangedAt >= ClickGuard;

    public bool DismissInfo(string infoId)
    {
        int removed = _infos.RemoveAll(i => string.Equals(i.Id, infoId, StringComparison.Ordinal));
        if (removed == 0) return false;
        _source.Apply(new MailGesture(MailGestureKind.DismissInfo, infoId));
        Raise(SessionChange.InfoLines);
        return true;
    }

    public int DismissAllInfo(MailFilter filter)
    {
        List<InfoLine> lines = [.. InfoLinesIn(filter)];
        foreach (InfoLine line in lines)
        {
            _infos.Remove(line);
            _source.Apply(new MailGesture(MailGestureKind.DismissInfo, line.Id));
        }
        foreach (ActivityEntry entry in _activity)
            if (AwaitsTheTrash(entry, filter)) _setAsideSeen.Add(entry.Id);
        if (lines.Count > 0) Raise(SessionChange.InfoLines);
        return lines.Count;
    }

    public void EndDay()
    {
        _rows.RemoveAll(r => r.IsTreated);
        _undoable.Clear();
        foreach (InfoLine line in _infos)
            _source.Apply(new MailGesture(MailGestureKind.DismissInfo, line.Id));
        _infos.Clear();
        for (int i = 0; i < _activity.Count; i++)
            if (_activity[i].AwaitsEndOfDay)
                _activity[i] = _activity[i] with { AwaitsEndOfDay = false };
        _source.Apply(new MailGesture(MailGestureKind.EndDay));
        Raise(SessionChange.Rows | SessionChange.InfoLines | SessionChange.Activity);
    }

    private void Treat(TriageRow row, GestureResult result)
    {
        row.Result = result;
        row.ChangedAt = Now;
        MailSubject subject = row.Subject;
        var entry = new ActivityEntry(
            $"a-{Guid.NewGuid():N}", ActivityPart.ByYou, Stamp(), subject.Id, subject.MailboxId, subject.AliasId,
            subject.Sentence, subject.Language, result, Reason: null);
        _activity.Insert(0, entry);
        row.ActivityId = entry.Id;
        _undoable.Remove(row.Id);
        _undoable.Add(row.Id);
        Raise(SessionChange.Rows | SessionChange.Activity);
    }
}
