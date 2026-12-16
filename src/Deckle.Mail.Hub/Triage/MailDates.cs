using System.Globalization;

namespace Deckle.Mail.Hub;

public static class MailDates
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    public static string Day(DateOnly day, DateOnly today)
        => day.Month == today.Month && day.Year == today.Year
            ? day.ToString("ddd d", English)
            : day.ToString("ddd d MMM", English);

    public static string Time(DateTimeOffset at) => at.ToString("HH:mm", English);


    public static DayHeading Heading(DateOnly day, DateOnly today)
        => day == today ? DayHeading.Today
            : day == today.AddDays(-1) ? DayHeading.Yesterday
            : DayHeading.Other;
}

public enum DayHeading
{
    Today,
    Yesterday,
    Other,
}
