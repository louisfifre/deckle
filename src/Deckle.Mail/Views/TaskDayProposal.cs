namespace Deckle.Mail;

public static class TaskDayProposal
{
    public const int DaysBeforeDeadline = 2;

    public static DateOnly? For(Deadline? deadline, DateOnly today)
    {
        if (deadline is null)
        {
            return null;
        }

        var proposed = deadline.Day.AddDays(-DaysBeforeDeadline);
        return proposed < today ? today : proposed;
    }
}
