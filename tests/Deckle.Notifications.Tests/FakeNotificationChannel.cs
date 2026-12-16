using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Notifications;

namespace Deckle.Notifications.Tests;

internal sealed class FakeNotificationChannel : INotificationChannel
{
    private readonly NotificationResponse? _cannedResponse;

    public FakeNotificationChannel(
        NotificationChannel channel = NotificationChannel.Toast,
        bool isAvailable = true,
        NotificationResponse? cannedResponse = null,
        bool returnsNull = false)
    {
        Channel = channel;
        IsAvailable = isAvailable;
        ReturnsNull = returnsNull;
        _cannedResponse = returnsNull ? null : (cannedResponse ?? new NotificationResponse("ok", null));
    }

    public NotificationChannel Channel { get; }

    public bool IsAvailable { get; set; }

    public bool ReturnsNull { get; set; }

    public Exception? ThrowOnPrompt { get; set; }

    public List<PromptCall> Calls { get; } = new();

    public TaskCompletionSource<NotificationResponse?>? PendingCompletion { get; set; }

    public async Task<NotificationResponse?> PromptAsync(
        NotificationDescriptor descriptor, object?[]? bodyArgs, CancellationToken ct)
    {
        Calls.Add(new PromptCall(descriptor, bodyArgs, ct));

        if (ThrowOnPrompt is not null)
        {
            throw ThrowOnPrompt;
        }

        if (PendingCompletion is not null)
        {
            using (ct.Register(() => PendingCompletion.TrySetCanceled(ct)))
            {
                return await PendingCompletion.Task.ConfigureAwait(false);
            }
        }

        ct.ThrowIfCancellationRequested();
        return _cannedResponse;
    }

    internal sealed record PromptCall(
        NotificationDescriptor Descriptor, object?[]? BodyArgs, CancellationToken Ct);
}
