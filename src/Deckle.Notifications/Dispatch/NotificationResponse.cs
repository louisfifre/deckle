namespace Deckle.Notifications;

public sealed record NotificationResponse(string ActionId, string? TextInput)
{
    public const string BodyActionId = "body";
}
