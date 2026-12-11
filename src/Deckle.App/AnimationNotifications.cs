using System.Collections.Generic;
using Deckle.Notifications;

namespace Deckle.App;

public static class AnimationNotifications
{
    public const string TurnOnAction = "turn_on";
    public const string LeaveOffAction = "leave_off";

    public static readonly NotificationDescriptor OfferOwnAnimations = new(
        Id: "appearance.offer_animations",
        Category: "appearance",
        TitleKey: "AnimationNotifications_Offer_Title",
        BodyKey: "AnimationNotifications_Offer_Body",
        Severity: NotificationSeverity.Info,
        Channel: NotificationChannel.Toast,
        Actions: new[]
        {
            new NotificationAction(TurnOnAction, "AnimationNotifications_Offer_TurnOn"),
            new NotificationAction(LeaveOffAction, "AnimationNotifications_Offer_LeaveOff"),
        });

    // Windows raises a toast's body action for any press on it, so only the explicit button may act
    public static bool ShouldTurnOn(NotificationResponse? response) =>
        response is { ActionId: TurnOnAction };

    public static IReadOnlyList<NotificationDescriptor> All { get; } = new[] { OfferOwnAnimations };
}
