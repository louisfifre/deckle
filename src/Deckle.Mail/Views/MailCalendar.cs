namespace Deckle.Mail;

internal static class MailCalendar
{
    public static DateOnly Today(DateTimeOffset now) => DayOf(now);

    public static DateOnly DayOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.DateTime);
}
