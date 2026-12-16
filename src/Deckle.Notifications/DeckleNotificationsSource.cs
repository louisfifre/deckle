using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Notifications;

[EventSource(Name = "Deckle-Notifications")]
public sealed class DeckleNotificationsSource : DeckleEventSource
{
    public static readonly DeckleNotificationsSource Log = new();

    private DeckleNotificationsSource() { }

    public const int EvtDispatcherInitialized       = 1;
    public const int EvtDispatcherInitializedDetail = 2;
    public const int EvtCatalogRegistered           = 3;
    public const int EvtNotificationShown           = 4;
    public const int EvtNotificationShownDetail     = 5;
    public const int EvtNotificationResponded       = 6;
    public const int EvtNotificationRespondedDetail = 7;
    public const int EvtNotificationDropped         = 8;
    public const int EvtPromptCancelled             = 10;
    public const int EvtToastsUnavailable           = 11;
    public const int EvtToastRegistrationFailed     = 12;
    public const int EvtNotificationCancelled       = 14;
    public const int EvtNotificationUnanswered      = 15;
    public const int EvtNotificationUnansweredDetail = 16;
    public const int EvtNotificationFailed          = 17;
    public const int EvtToastWithdrawFailed         = 19;
    public const int EvtToastWithdrawRecovered      = 20;

    [Event(EvtDispatcherInitialized,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Notification dispatcher initialized")]
    public void DispatcherInitialized()
    {
        if (IsEnabled()) WriteEvent(EvtDispatcherInitialized);
    }

    [Event(EvtDispatcherInitializedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "channels={0} | channel_count={1}")]
    public void DispatcherInitializedDetail(string channels, int channel_count)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtDispatcherInitializedDetail, channels, channel_count);
    }

    [Event(EvtCatalogRegistered,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "notification_ids={0} | descriptor_count={1}")]
    public void CatalogRegistered(string notification_ids, int descriptor_count)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtCatalogRegistered, notification_ids, descriptor_count);
    }

    [Event(EvtNotificationShown,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Showing a notification")]
    public void NotificationShown(string notification_id)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationShown, notification_id);
    }

    [Event(EvtNotificationShownDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "notification_id={0} | channel={1} | severity={2}")]
    public void NotificationShownDetail(string notification_id, string channel, string severity)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtNotificationShownDetail, notification_id, channel, severity);
    }

    [Event(EvtNotificationResponded,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "A notification was answered")]
    public void NotificationResponded(string notification_id)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationResponded, notification_id);
    }

    [Event(EvtNotificationRespondedDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "notification_id={0} | action_id={1} | has_text_input={2}")]
    public void NotificationRespondedDetail(string notification_id, string action_id, int has_text_input)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtNotificationRespondedDetail, notification_id, action_id, has_text_input);
    }

    [Event(EvtNotificationDropped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A notification was dropped because no channel could show it\nnotification_id={0} | reason={1}")]
    public void NotificationDropped(string notification_id, string reason)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationDropped, notification_id, reason);
    }

    [Event(EvtPromptCancelled,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "notification_id={0}")]
    public void PromptCancelled(string notification_id)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtPromptCancelled, notification_id);
    }

    [Event(EvtNotificationCancelled,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "A notification prompt was cancelled")]
    public void NotificationCancelled(string notification_id)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationCancelled, notification_id);
    }

    [Event(EvtNotificationUnanswered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "A notification went unanswered")]
    public void NotificationUnanswered(string notification_id)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationUnanswered, notification_id);
    }

    [Event(EvtNotificationUnansweredDetail,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "notification_id={0} | channel={1}")]
    public void NotificationUnansweredDetail(string notification_id, string channel)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Push)) return;
        WriteEvent(EvtNotificationUnansweredDetail, notification_id, channel);
    }

    [Event(EvtNotificationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A notification channel failed to deliver, so the notification may not have shown\nnotification_id={0} | ex_type={1} | ex_message={2}")]
    public void NotificationFailed(string notification_id, string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtNotificationFailed, notification_id, ex_type, ex_message);
    }

    [Event(EvtToastsUnavailable,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Deckle runs as administrator, so its notifications cannot show as toasts")]
    public void ToastsUnavailable()
    {
        if (IsEnabled()) WriteEvent(EvtToastsUnavailable);
    }

    [Event(EvtToastRegistrationFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "Toast notifications could not be registered with Windows, so toasts may not show\nex_type={0} | ex_message={1}")]
    public void ToastRegistrationFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtToastRegistrationFailed, ex_type, ex_message);
    }

    [Event(EvtToastWithdrawFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A toast could not be withdrawn and stays on screen\nex_type={0} | ex_message={1}")]
    public void ToastWithdrawFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtToastWithdrawFailed, ex_type, ex_message);
    }

    [Event(EvtToastWithdrawRecovered,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Tags = ObservationTags.Milestone,
           Message = "Toast withdrawal works again")]
    public void ToastWithdrawRecovered()
    {
        if (IsEnabled()) WriteEvent(EvtToastWithdrawRecovered);
    }
}
