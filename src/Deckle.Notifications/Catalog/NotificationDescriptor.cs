using System.Collections.Generic;
using Deckle.Localization;

namespace Deckle.Notifications;

public enum NotificationSeverity
{
    Info,
    Warning,
    Error,
}

public enum NotificationChannel
{
    Toast,
}

public sealed record NotificationDescriptor(
    string Id,
    string Category,
    string TitleKey,
    string BodyKey,
    NotificationSeverity Severity,
    NotificationChannel Channel,
    IReadOnlyList<NotificationAction> Actions,
    NotificationTextInput? TextInput = null);
