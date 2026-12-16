using System.Globalization;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Mail.Hub;

internal static partial class MailText
{
    private const string Library = "Deckle.Mail.Hub";

    public static string Get(string key) => Loc.GetFrom(Library, key);

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Get(key), args);

    public static string AddTask(DateOnly? proposed, DateOnly today)
        => proposed is not { } day ? Get("Task_Add")
            : day == today ? Format("Task_AddFor_Format", Get("Task_Today"))
            : Format("Task_AddFor_Format", NoBreak(MailDates.Day(day, today)));

    public static string Result(GestureResult result, DateOnly today)
        => result.Kind == GestureKind.Trash ? Get("Result_MovedToTrash")
            : result.TaskDay is not { } day ? Get("Result_TaskNoDay")
            : day == today ? Format("Result_TaskFor_Format", Get("Task_Today"))
            : Format("Result_TaskFor_Format", NoBreak(MailDates.Day(day, today)));

    public static string Reason(SetAsideReason reason) => reason switch
    {
        SetAsideReason.Newsletter => Get("Reason_Newsletter"),
        SetAsideReason.Promotion => Get("Reason_Promotion"),
        SetAsideReason.Receipt => Get("Reason_Receipt"),
        _ => Get("Reason_NoActionNeeded"),
    };

    public static string Mark(SubjectMark mark) => mark switch
    {
        SubjectMark.Unreadable => Get("Mark_Unreadable"),
        SubjectMark.SenderNotVerified => Get("Mark_SenderNotVerified"),
        _ => "",
    };

    public static string Heading(DateOnly day, DateOnly today) => MailDates.Heading(day, today) switch
    {
        DayHeading.Today => Get("Day_Today"),
        DayHeading.Yesterday => Get("Day_Yesterday"),
        _ => MailDates.Day(day, today),
    };

    public static string DayAndTime(DateTimeOffset at, DateOnly today)
        => Format("Date_DayAndTime_Format", MailDates.Day(DateOnly.FromDateTime(at.DateTime), today), MailDates.Time(at));

    public static string Size(long bytes)
        => bytes < 1024 ? Format("Size_Bytes_Format", bytes)
            : bytes < 1024 * 1024 ? Format("Size_Kilobytes_Format", Math.Max(1, bytes / 1024))
            : Format("Size_Megabytes_Format", (bytes / (1024.0 * 1024.0)).ToString("0.#", CultureInfo.GetCultureInfo("en-US")));

    public static string Typeset(string sentence)
    {
        string bound = HourUnit().Replace(sentence, " ");
        return RangeDash().Replace(bound, " –⁠ ");
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<=\d) (?=h\b)")]
    private static partial System.Text.RegularExpressions.Regex HourUnit();

    [System.Text.RegularExpressions.GeneratedRegex(@"(?<=\S) – (?=\d)")]
    private static partial System.Text.RegularExpressions.Regex RangeDash();

    public static string NoBreak(string text) => text.Replace(' ', ' ');
}
