using System.Collections.Generic;

using Deckle.Notifications;

namespace Deckle.Setup;

public static class SetupNotifications
{
    public const string ViewActionId = "view";

    public static bool ShouldOpenUpdateWindow(NotificationResponse? response) =>
        response is { ActionId: ViewActionId or NotificationResponse.BodyActionId };

    public static readonly NotificationDescriptor UpdateAvailable = new(
        Id: "setup.update_available",
        Category: "setup",
        TitleKey: "SetupNotifications_UpdateAvailable_Title",
        BodyKey: "SetupNotifications_UpdateAvailable_Body_Format",
        Severity: NotificationSeverity.Info,
        Channel: NotificationChannel.Toast,
        Actions: new[]
        {
            new NotificationAction(ViewActionId, "SetupNotifications_UpdateAvailable_View"),
            new NotificationAction("later", "SetupNotifications_UpdateAvailable_Later"),
        });

    public static IReadOnlyList<NotificationDescriptor> All { get; } = new[] { UpdateAvailable };
}
