using System.Collections.Generic;
using Deckle.Notifications;

namespace Deckle.App;

public static class AutocorrectNotifications
{
    public const string EnableAction = "enable";
    public const string DeclineAction = "decline";

    public static readonly NotificationDescriptor Enroll = new(
        Id: "autocorrect.enroll",
        Category: "autocorrect",
        TitleKey: "AutocorrectNotifications_Enroll_Title",
        BodyKey: "AutocorrectNotifications_Enroll_Body",
        Severity: NotificationSeverity.Info,
        Channel: NotificationChannel.Toast,
        Actions: new[]
        {
            new NotificationAction(EnableAction, "AutocorrectNotifications_Enroll_Enable"),
            new NotificationAction(DeclineAction, "AutocorrectNotifications_Enroll_Decline"),
        });

    public static IReadOnlyList<NotificationDescriptor> All { get; } = new[] { Enroll };
}
