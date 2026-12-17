using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Deckle.Diagnostics;
using Microsoft.Windows.AppNotifications;

namespace Deckle.Notifications;

internal sealed class ToastActivation
{
    private readonly AppNotificationManager _manager = AppNotificationManager.Default;

    private readonly ConcurrentDictionary<string, TaskCompletionSource<NotificationResponse?>> _pending = new();

    public bool RegistrationSucceeded { get; private set; }

    public ToastActivation()
    {
        _manager.NotificationInvoked += OnNotificationInvoked;

        try
        {
            _manager.Register();
            RegistrationSucceeded = true;
        }
        catch (Exception ex)
        {
            RegistrationSucceeded = false;
            DeckleNotificationsSource.Log.ToastRegistrationFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    public AppNotificationManager Manager => _manager;

    public AppNotificationSetting Setting => _manager.Setting;

    public void RegisterPending(string nonce, TaskCompletionSource<NotificationResponse?> tcs)
        => _pending[nonce] = tcs;

    public void RemovePending(string nonce)
        => _pending.TryRemove(nonce, out _);

    private void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        if (!args.Arguments.TryGetValue("nonce", out var nonce) || string.IsNullOrEmpty(nonce))
        {
            return;
        }
        if (!_pending.TryRemove(nonce, out var tcs))
        {
            return;
        }

        var actionId = args.Arguments.TryGetValue("action", out var a) && !string.IsNullOrEmpty(a)
            ? a
            : NotificationResponse.BodyActionId;

        string? textInput = null;
        if (args.UserInput.Count > 0)
        {
            foreach (var pair in args.UserInput)
            {
                textInput = pair.Value;
                break;
            }
        }

        if (string.IsNullOrEmpty(textInput))
        {
            textInput = null;
        }

        tcs.TrySetResult(new NotificationResponse(actionId, textInput));
    }
}
