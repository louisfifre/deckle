namespace Deckle.Mail;

public sealed record Deadline(DateOnly Day, TimeOnly? Time = null) : IComparable<Deadline>
{
    public int CompareTo(Deadline? other)
    {
        if (other is null)
        {
            return 1;
        }

        var byDay = Day.CompareTo(other.Day);
        if (byDay != 0)
        {
            return byDay;
        }

        return (Time, other.Time) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            ({ } mine, { } theirs) => mine.CompareTo(theirs),
        };
    }
}
