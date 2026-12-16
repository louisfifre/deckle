using System;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Diagnostics;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Deckle.Localization;

namespace Deckle.Notifications;

// Windows silently drops toasts raised by an elevated process.
// With notifications turned off, Windows makes Show succeed silently and presents nothing.
public sealed class ToastChannel : INotificationChannel
{
    private static readonly TimeSpan PromptLifetime = TimeSpan.FromMinutes(15);

    private readonly ToastActivation _activation = new();
    private readonly ToastWithdrawIncident _withdrawIncident = new();
    private readonly bool _isElevated;

    public ToastChannel()
    {
        _isElevated = DetectElevated();
        if (_isElevated) ReportElevated();
    }

    internal static void ReportElevated()
    {
        DeckleNotificationsSource.Log.ToastsUnavailable();
        UserIncidentRegistry.Instance.Open(UserIncidents.ToastsElevated, "elevated");
    }

    public NotificationChannel Channel => NotificationChannel.Toast;

    public bool IsAvailable
        => _activation.RegistrationSucceeded
           && !_isElevated
           && _activation.Setting == AppNotificationSetting.Enabled;

    public Task<NotificationResponse?> PromptAsync(
        NotificationDescriptor descriptor,
        object?[]? bodyArgs,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        ct.ThrowIfCancellationRequested();

        var title = Loc.Get(descriptor.TitleKey);
        var body = bodyArgs is { Length: > 0 }
            ? Loc.Format(descriptor.BodyKey, bodyArgs)
            : Loc.Get(descriptor.BodyKey);

        var nonce = Guid.NewGuid().ToString("n");

        var builder = new AppNotificationBuilder()
            .AddArgument("action", NotificationResponse.BodyActionId)
            .AddArgument("nonce", nonce)
            .AddText(title)
            .AddText(body);

        if (descriptor.TextInput is { } input)
        {
            builder.AddTextBox(input.Id, Loc.Get(input.PlaceholderKey), string.Empty);
        }

        for (int i = 0; i < descriptor.Actions.Count; i++)
        {
            var action = descriptor.Actions[i];
            var button = new AppNotificationButton(Loc.Get(action.LabelKey))
                .AddArgument("action", action.Id)
                .AddArgument("nonce", nonce);

            if (descriptor.TextInput is { } ti && i == 0)
            {
                button.SetInputId(ti.Id);
            }

            builder.AddButton(button);
        }

        var notification = builder.BuildNotification();

        notification.Expiration = DateTimeOffset.Now + PromptLifetime;

        notification.Tag = nonce;

        var tcs = new TaskCompletionSource<NotificationResponse?>(TaskCreationOptions.RunContinuationsAsynchronously);

        _activation.RegisterPending(nonce, tcs);

        if (ct.CanBeCanceled)
        {
            var registration = ct.Register(() =>
            {
                _activation.RemovePending(nonce);
                tcs.TrySetCanceled(ct);
                _ = WithdrawAsync(nonce);
            });
            _ = tcs.Task.ContinueWith(
                static (_, state) => ((CancellationTokenRegistration)state!).Dispose(),
                registration,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        var expiry = new CancellationTokenSource(PromptLifetime);
        expiry.Token.Register(() =>
        {
            _activation.RemovePending(nonce);
            tcs.TrySetResult(null);
        });
        _ = tcs.Task.ContinueWith(
            static (_, state) => ((CancellationTokenSource)state!).Dispose(),
            expiry,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        if (tcs.Task.IsCompleted) return tcs.Task;

        _activation.Manager.Show(notification);

        if (tcs.Task.IsCompleted) _ = WithdrawAsync(nonce);

        return tcs.Task;
    }

    private async Task WithdrawAsync(string nonce)
    {
        try
        {
            await _activation.Manager.RemoveByTagAsync(nonce);
            _withdrawIncident.Succeeded();
        }
        catch (Exception ex)
        {
            _withdrawIncident.Failed(ex);
        }
    }

    private static bool DetectElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
