namespace Deckle.Input;

public sealed record ContactFrame(
    TouchpadContact[] Contacts,
    int ContactCount,
    bool ButtonDown,
    uint ScanTime,
    double TimestampMs,
    int ReportCount)
{
    public int TipCount
    {
        get
        {
            int tips = 0;
            foreach (var c in Contacts)
                if (c.Tip) tips++;
            return tips;
        }
    }
}
