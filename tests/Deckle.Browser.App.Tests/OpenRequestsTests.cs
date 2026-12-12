using System.Collections.Concurrent;
using Xunit;

namespace Deckle.Browser.App.Tests;

// A second copy hands its request to the running one: the line it sends is
// the line the running one receives, request after request. Each test speaks
// over a pipe of its own, never the running Deckle Browser's.
[Trait("Category", "unit")]
public sealed class OpenRequestsTests : IDisposable
{
    private readonly string _pipe = "Deckle.Browser.Open.Test." + Guid.NewGuid().ToString("N");
    private readonly CancellationTokenSource _stop = new();

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    [Fact]
    public void TheRunningCopyReceivesEachRequestAsSent()
    {
        var received = new BlockingCollection<string>();
        OpenRequests.Listen(_pipe, received.Add, _stop.Token);

        Assert.True(OpenRequests.TrySend(_pipe, "https://example.com:8443/#/dashboard"));
        Assert.True(OpenRequests.TrySend(_pipe, ""));

        Assert.True(received.TryTake(out string? first, TimeSpan.FromSeconds(5)));
        Assert.Equal("https://example.com:8443/#/dashboard", first);
        Assert.True(received.TryTake(out string? second, TimeSpan.FromSeconds(5)));
        Assert.Equal("", second);
    }

    [Fact]
    public void WithNoRunningCopyTheRequestIsNotHanded() =>
        Assert.False(OpenRequests.TrySend(_pipe, "https://example.com/"));
}
