namespace Deckle.Input;

public sealed class ContactFrameAssembler
{
    private readonly List<TouchpadContact> _pending = new();
    private int _pendingTarget;
    private uint _pendingScanTime;
    private bool _pendingButton;
    private int _pendingReports;

    public long OrphanContinuations { get; private set; }
    public long IncompleteFlushes   { get; private set; }
    public long ScanTimeMismatches  { get; private set; }

    public ContactFrame? Add(TouchpadReport report, double timestampMs)
    {
        if (report.ContactCount > 0)
        {
            if (_pendingTarget > 0)
            {
                IncompleteFlushes++;
                Reset();
            }

            if (report.Contacts.Length >= report.ContactCount)
            {
                return new ContactFrame(
                    Take(report.Contacts, report.ContactCount),
                    report.ContactCount,
                    report.ButtonDown,
                    report.ScanTime,
                    timestampMs,
                    ReportCount: 1);
            }

            _pendingTarget   = report.ContactCount;
            _pendingScanTime = report.ScanTime;
            _pendingButton   = report.ButtonDown;
            _pendingReports  = 1;
            _pending.AddRange(report.Contacts);
            return null;
        }

        if (_pendingTarget == 0)
        {
            OrphanContinuations++;
            return null;
        }

        if (report.ScanTime != _pendingScanTime)
        {
            ScanTimeMismatches++;
            Reset();
            return null;
        }

        _pendingReports++;
        int needed = _pendingTarget - _pending.Count;
        for (int i = 0; i < report.Contacts.Length && i < needed; i++)
            _pending.Add(report.Contacts[i]);

        if (_pending.Count < _pendingTarget) return null;

        var frame = new ContactFrame(
            _pending.ToArray(),
            _pendingTarget,
            _pendingButton || report.ButtonDown,
            _pendingScanTime,
            timestampMs,
            _pendingReports);
        Reset();
        return frame;
    }

    private static TouchpadContact[] Take(TouchpadContact[] contacts, int count)
    {
        if (contacts.Length == count) return contacts;
        var taken = new TouchpadContact[count];
        Array.Copy(contacts, taken, count);
        return taken;
    }

    private void Reset()
    {
        _pending.Clear();
        _pendingTarget   = 0;
        _pendingScanTime = 0;
        _pendingButton   = false;
        _pendingReports  = 0;
    }
}
