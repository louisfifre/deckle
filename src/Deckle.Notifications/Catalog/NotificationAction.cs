namespace Deckle.Notifications;

public sealed record NotificationAction(string Id, string LabelKey);

public sealed record NotificationTextInput(string Id, string PlaceholderKey);
