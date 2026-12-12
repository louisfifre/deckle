using System.Net;
using System.Net.Sockets;
using System.Text;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Anytype.Tests;

// The supervisor probes the backend every 30 s for as long as Deckle runs. A
// line per probe that only repeated healthy=True filled the trace, so the probe
// writes its line when the outcome changes, and still counts every probe for
// the stall watch. The class joins the serialized collection: its events belong
// to the process-wide Deckle-Anytype provider, as the hot-loop counts do.
[Collection(AnytypeHotLoopCollection.Name)]
[Trait("Category", "observability")]
public sealed class BackendHealthProbeLogTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Category", "regression")]
    public async Task ThreeHealthyProbesWriteOneLineAndCountThree()
    {
        using var backend = new LoopbackBackend();
        using IBackendHealthProbe probe = new BackendHealthProbe(backend.BaseUrl);
        using var listener = new TestEventListener("Deckle-Anytype");
        long before = HotLoops.AnytypeHealthProbe.Total;

        for (int i = 0; i < 3; i++)
            Assert.True((await probe.ProbeAsync(Ct)).Healthy);

        Assert.Single(listener.Events, e => e.EventId == DeckleAnytypeSource.EvtBackendHealthProbed);
        Assert.True(HotLoops.AnytypeHealthProbe.Total >= before + 3);
    }

    [Fact]
    public async Task AProbeWhoseOutcomeChangesWritesItsLine()
    {
        using var backend = new LoopbackBackend();
        using IBackendHealthProbe probe = new BackendHealthProbe(backend.BaseUrl);
        using var listener = new TestEventListener("Deckle-Anytype");

        await probe.ProbeAsync(Ct);
        backend.Status = HttpStatusCode.ServiceUnavailable;
        Assert.False((await probe.ProbeAsync(Ct)).Healthy);
        backend.Status = HttpStatusCode.OK;
        await probe.ProbeAsync(Ct);

        Assert.Equal(3, listener.Events.Count(e => e.EventId == DeckleAnytypeSource.EvtBackendHealthProbed));
    }

    // A loopback listener that answers every request with Status and closes
    // the connection, standing in for the backend's REST listener.
    private sealed class LoopbackBackend : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _serve;

        public LoopbackBackend()
        {
            _listener.Start();
            _serve = Task.Run(ServeAsync);
        }

        public volatile HttpStatusCode Status = HttpStatusCode.OK;

        public string BaseUrl => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    using TcpClient client = await _listener.AcceptTcpClientAsync(_stop.Token);
                    using NetworkStream stream = client.GetStream();
                    var buffer = new byte[4096];
                    _ = await stream.ReadAsync(buffer, _stop.Token);
                    byte[] reply = Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 {(int)Status} X\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(reply, _stop.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
            try { _serve.Wait(TimeSpan.FromSeconds(5)); } catch (AggregateException) { }
            _stop.Dispose();
        }
    }
}
