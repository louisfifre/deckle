using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Diagnostics;

namespace Deckle.Notifications;

public sealed class NotificationDispatcher
{
    private readonly IReadOnlyDictionary<NotificationChannel, INotificationChannel> _channels;

    public static NotificationDispatcher? Instance { get; private set; }

    public NotificationCatalog Catalog { get; } = new();

    private NotificationDispatcher(INotificationChannel[] channels)
    {
        var map = new Dictionary<NotificationChannel, INotificationChannel>();
        foreach (var channel in channels)
        {
            map[channel.Channel] = channel;
        }
        _channels = map;
    }

    public static NotificationDispatcher Initialize(params INotificationChannel[] channels)
    {
        ArgumentNullException.ThrowIfNull(channels);

        var dispatcher = new NotificationDispatcher(channels);
        Instance = dispatcher;

        DeckleNotificationsSource.Log.DispatcherInitialized();
        if (DeckleNotificationsSource.Log.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push))
        {
            var names = new string[channels.Length];
            for (int i = 0; i < channels.Length; i++)
            {
                names[i] = channels[i].Channel.ToString();
            }
            DeckleNotificationsSource.Log.DispatcherInitializedDetail(string.Join(",", names), channels.Length);
        }

        return dispatcher;
    }

    public bool CanPrompt(NotificationDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        return Catalog.IsRegistered(descriptor.Id)
               && _channels.TryGetValue(descriptor.Channel, out var channel)
               && channel.IsAvailable;
    }

    public async Task<NotificationResponse?> PromptAsync(
        NotificationDescriptor descriptor,
        object?[]? bodyArgs = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        if (!Catalog.IsRegistered(descriptor.Id))
        {
            throw new InvalidOperationException(
                $"Notification '{descriptor.Id}' is not registered in the catalog. Register it at boot before prompting.");
        }

        if (!_channels.TryGetValue(descriptor.Channel, out var channel) || !channel.IsAvailable)
        {
            DeckleNotificationsSource.Log.NotificationDropped(
                descriptor.Id, channel is null ? "no_channel" : "channel_unavailable");
            return null;
        }

        DeckleNotificationsSource.Log.NotificationShown(descriptor.Id);
        if (DeckleNotificationsSource.Log.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push))
        {
            DeckleNotificationsSource.Log.NotificationShownDetail(
                descriptor.Id, descriptor.Channel.ToString(), descriptor.Severity.ToString());
        }

        try
        {
            var response = await channel.PromptAsync(descriptor, bodyArgs, ct).ConfigureAwait(false);

            if (response is null)
            {
                DeckleNotificationsSource.Log.NotificationUnanswered(descriptor.Id);
                if (DeckleNotificationsSource.Log.IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push))
                {
                    DeckleNotificationsSource.Log.NotificationUnansweredDetail(
                        descriptor.Id, descriptor.Channel.ToString());
                }
                return null;
            }

            DeckleNotificationsSource.Log.NotificationResponded(descriptor.Id);
            if (DeckleNotificationsSource.Log.IsEnabled())
            {
                DeckleNotificationsSource.Log.NotificationRespondedDetail(
                    descriptor.Id, response.ActionId, response.TextInput is null ? 0 : 1);
            }

            return response;
        }
        catch (OperationCanceledException)
        {
            DeckleNotificationsSource.Log.NotificationCancelled(descriptor.Id);
            if (DeckleNotificationsSource.Log.IsEnabled())
            {
                DeckleNotificationsSource.Log.PromptCancelled(descriptor.Id);
            }
            throw;
        }
        catch (Exception ex)
        {
            DeckleNotificationsSource.Log.NotificationFailed(
                descriptor.Id, ExceptionTypeName.Of(ex), ex.Message);
            throw;
        }
    }
}
