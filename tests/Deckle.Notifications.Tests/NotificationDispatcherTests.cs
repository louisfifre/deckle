using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Notifications;
using Xunit;

namespace Deckle.Notifications.Tests;

[Collection(NotificationDispatcherCollection.Name)]
[Trait("Category", "unit")]
public class NotificationDispatcherTests
{
    [Fact]
    public async Task PromptOnAnUnregisteredDescriptorThrowsInvalidOperationException()
    {
        var channel = new FakeNotificationChannel();
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.never_registered");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.PromptAsync(descriptor, ct: TestContext.Current.CancellationToken));

        Assert.Empty(channel.Calls);
    }

    [Fact]
    public async Task RegisteredDescriptorRoutesToTheMatchingChannelAndReturnsItsResponse()
    {
        var canned = new NotificationResponse("enroll", "typed text");
        var channel = new FakeNotificationChannel(cannedResponse: canned);
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.enroll");
        dispatcher.Catalog.Register(new[] { descriptor });

        var response = await dispatcher.PromptAsync(
            descriptor, ct: TestContext.Current.CancellationToken);

        Assert.Same(canned, response);
        var call = Assert.Single(channel.Calls);
        Assert.Equal(descriptor, call.Descriptor);
    }

    [Fact]
    public async Task BodyArgsArePassedThroughToTheChannel()
    {
        var channel = new FakeNotificationChannel();
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.with_args");
        dispatcher.Catalog.Register(new[] { descriptor });
        var args = new object?[] { "Notepad" };

        await dispatcher.PromptAsync(descriptor, args, TestContext.Current.CancellationToken);

        var call = Assert.Single(channel.Calls);
        Assert.Same(args, call.BodyArgs);
    }

    [Fact]
    public void CanPromptFollowsTheRegistrationAndTheChannelsLiveAvailability()
    {
        var channel = new FakeNotificationChannel();
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.can_prompt");

        Assert.False(dispatcher.CanPrompt(descriptor));

        dispatcher.Catalog.Register(new[] { descriptor });
        Assert.True(dispatcher.CanPrompt(descriptor));

        channel.IsAvailable = false;
        Assert.False(dispatcher.CanPrompt(descriptor));
    }

    [Fact]
    public async Task AnUnavailableChannelReturnsNullWithoutPrompting()
    {
        var channel = new FakeNotificationChannel(isAvailable: false);
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.unavailable");
        dispatcher.Catalog.Register(new[] { descriptor });

        var response = await dispatcher.PromptAsync(
            descriptor, ct: TestContext.Current.CancellationToken);

        Assert.Null(response);
        Assert.Empty(channel.Calls);
    }

    [Fact]
    public async Task NoChannelForTheDescriptorPreferenceReturnsNull()
    {
        var dispatcher = NotificationDispatcher.Initialize();
        var descriptor = Descriptors.Make("playground.no_channel");
        dispatcher.Catalog.Register(new[] { descriptor });

        var response = await dispatcher.PromptAsync(
            descriptor, ct: TestContext.Current.CancellationToken);

        Assert.Null(response);
    }

    [Fact]
    public async Task WhenTwoChannelsClaimTheSameKindTheLastWiredWins()
    {
        var first = new FakeNotificationChannel(
            cannedResponse: new NotificationResponse("first", null));
        var second = new FakeNotificationChannel(
            cannedResponse: new NotificationResponse("second", null));
        var dispatcher = NotificationDispatcher.Initialize(first, second);
        var descriptor = Descriptors.Make("playground.last_writer");
        dispatcher.Catalog.Register(new[] { descriptor });

        var response = await dispatcher.PromptAsync(
            descriptor, ct: TestContext.Current.CancellationToken);

        Assert.Equal("second", response?.ActionId);
        Assert.Single(second.Calls);
        Assert.Empty(first.Calls);
    }

    [Fact]
    public async Task AnUnansweredChannelReturnsNullWithoutThrowing()
    {
        var channel = new FakeNotificationChannel(returnsNull: true);
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.unanswered");
        dispatcher.Catalog.Register(new[] { descriptor });

        var response = await dispatcher.PromptAsync(
            descriptor, ct: TestContext.Current.CancellationToken);

        Assert.Null(response);
        Assert.Single(channel.Calls);
    }

    [Fact]
    public async Task CancellationPropagatesAsTaskCanceledException()
    {
        var channel = new FakeNotificationChannel
        {
            PendingCompletion = new TaskCompletionSource<NotificationResponse?>(),
        };
        var dispatcher = NotificationDispatcher.Initialize(channel);
        var descriptor = Descriptors.Make("playground.cancel");
        dispatcher.Catalog.Register(new[] { descriptor });

        using var cts = new CancellationTokenSource();
        var prompt = dispatcher.PromptAsync(descriptor, ct: cts.Token);
        cts.Cancel();

        await Assert.ThrowsAsync<TaskCanceledException>(() => prompt);
    }
}
