using System;
using System.Collections.Generic;
using Deckle.Notifications;

namespace Deckle.Notifications.Tests;

internal static class Descriptors
{
    public static NotificationDescriptor Make(
        string id,
        NotificationChannel channel = NotificationChannel.Toast,
        NotificationSeverity severity = NotificationSeverity.Info)
        => new(
            Id: id,
            Category: "test",
            TitleKey: "Test_Title",
            BodyKey: "Test_Body",
            Severity: severity,
            Channel: channel,
            Actions: Array.Empty<NotificationAction>(),
            TextInput: null);
}
