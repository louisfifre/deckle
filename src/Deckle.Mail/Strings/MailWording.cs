using System.Globalization;
using System.Resources;

namespace Deckle.Mail;

public static class MailWording
{
    private static readonly ResourceManager s_strings =
        new("Deckle.Mail.Strings.MailStrings", typeof(MailWording).Assembly);

    private static readonly CultureInfo s_english = CultureInfo.InvariantCulture;

    public static string Inbox => Text("Inbox");

    public static string NothingWaiting => Text("NothingWaiting");

    public static string SenderNotVerified => Text("SenderNotVerified");

    public static string BackInTriage => Text("BackInTriage");

    public static string Day(DateOnly day, DateOnly today)
    {
        var sameMonth = day.Year == today.Year && day.Month == today.Month;
        return day.ToString(Text(sameMonth ? "DayFormat" : "DayWithMonthFormat"), s_english);
    }

    public static string Result(TreatmentResult result, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Kind switch
        {
            TreatmentKind.Task when result.TaskDay is null => Text("TaskWithoutDay"),
            TreatmentKind.Task when result.TaskDay == today => Text("TaskForToday"),
            TreatmentKind.Task => Format("TaskForDay", Day(result.TaskDay!.Value, today)),
            TreatmentKind.Trash => Text("MovedToTrash"),
            TreatmentKind.Dismissal => Text("Dismissed"),
            _ => throw new ArgumentOutOfRangeException(nameof(result)),
        };
    }

    public static string AddTask(DateOnly? proposedDay, DateOnly today) =>
        proposedDay is { } day ? Format("AddTaskForDay", Day(day, today)) : Text("AddTask");

    public static string Label(UnreadableReason reason) => reason switch
    {
        UnreadableReason.ImagesOnly => Text("UnreadableImagesOnly"),
        UnreadableReason.Encrypted => Text("UnreadableEncrypted"),
        _ => throw new ArgumentOutOfRangeException(nameof(reason)),
    };

    public static string Label(SetAsideReason reason) => reason switch
    {
        SetAsideReason.Newsletter => Text("ReasonNewsletter"),
        SetAsideReason.Promotion => Text("ReasonPromotion"),
        SetAsideReason.Receipt => Text("ReasonReceipt"),
        SetAsideReason.NoActionNeeded => Text("ReasonNoActionNeeded"),
        _ => throw new ArgumentOutOfRangeException(nameof(reason)),
    };

    public static string Summary(DaySummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var parts = new List<string> { Text("SummaryToday") };
        if (summary.Tasks > 0)
        {
            parts.Add(Format(summary.Tasks == 1 ? "SummaryTaskOne" : "SummaryTaskMany", summary.Tasks));
        }

        if (summary.MovedToTrash > 0)
        {
            parts.Add(Format("SummaryMovedToTrash", summary.MovedToTrash));
        }

        if (summary.Dismissed > 0)
        {
            parts.Add(Format("SummaryDismissed", summary.Dismissed));
        }

        return string.Join(Text("SummarySeparator"), parts);
    }

    private static string Text(string key) =>
        s_strings.GetString(key, s_english)
        ?? throw new MissingManifestResourceException($"Deckle Mail has no text under the key '{key}'.");

    private static string Format(string key, object argument) =>
        string.Format(s_english, Text(key), argument);
}
