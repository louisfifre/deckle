using System.Threading;
using System.Threading.Tasks;
using Deckle.Localization;

namespace Deckle.Notifications;

public interface INotificationChannel
{
    NotificationChannel Channel { get; }

    bool IsAvailable { get; }

    Task<NotificationResponse?> PromptAsync(NotificationDescriptor descriptor, object?[]? bodyArgs, CancellationToken ct);
}
