using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;

namespace Deckle.Browser.App;

// D8.6, "the lists never delay the launch": a launch on the real blocker, not the
// one local rule the other walks pin. Its lists are kept in the Filters folder, so
// the engine is built from them at once, and they are old enough to be refreshed.
// The refresh is the product's own HttpClient; it takes the process's proxy from the
// environment, and this walk sets that proxy to a stand-in on the loopback address
// that accepts the connection and never answers. So the refresh is in flight for as
// long as the run lasts, and nothing leaves the machine: before the window is made
// the walk asks the framework which proxy the list addresses go through, and does
// not go on when it is not the stand-in.
//
// The clause: the window is shown, with its tab listed, while the blocker's load is
// not finished (BrowserAdblock.Ready is not complete), and the stand-in has seen the
// refresh's connection, proof that the refresh was running (not skipped).
//
// Nothing here changes the product: the Filters folder is the data root's own, the
// proxy is the process's environment.
internal static class ListsLaunchWalk
{
    public const string Slug = "lists-launch";
    private const string Check = "d8.6-launch-not-delayed-by-lists";

    public static async Task RunAsync(BrowserWalkContext context)
    {
        string folder = context.OutputFolder;
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int connections = 0;
        var held = new List<TcpClient>();
        using var stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync(stop.Token);
                    lock (held) held.Add(client);
                    Interlocked.Increment(ref connections);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException) { }
        });

        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string proxy = $"http://127.0.0.1:{port}";
        foreach (string name in new[] { "HTTPS_PROXY", "HTTP_PROXY", "ALL_PROXY" }) Environment.SetEnvironmentVariable(name, proxy);
        Environment.SetEnvironmentVariable("NO_PROXY", null);

        // The proxy every list address goes through, as the framework answers: the stand-in, not bypassed.
        var addresses = Deckle.Browser.FilterLists.All.Select(s => s.Address).ToList();
        int routed = addresses.Count(a =>
        {
            Uri? through = HttpClient.DefaultProxy.GetProxy(a);
            return through is not null && through.Port == port && through.IsLoopback && !HttpClient.DefaultProxy.IsBypassed(a);
        });
        if (routed != addresses.Count)
        {
            WalkChecks.Write(folder, Check, false, $"proxyRouted=False routed={routed} of {addresses.Count}: the walk did not start the window, so that no list is fetched from the network");
            return;
        }

        // Stale lists: each source's file, written ten days ago, so that a refresh is due.
        string filters = BrowserAdblock.FiltersDirectory;
        Directory.CreateDirectory(filters);
        int seeded = 0;
        foreach (Deckle.Browser.FilterLists.Source source in Deckle.Browser.FilterLists.All)
        {
            string path = Path.Combine(filters, source.FileName);
            if (source.FileName == Deckle.Browser.FilterLists.Resources.FileName)
                File.WriteAllText(path, "[]");
            else
                File.WriteAllLines(path, ["! seeded for the walk", .. Enumerable.Range(0, 2000).Select(i => $"||seeded-{source.FileName.Length}-{i}.invalid^")]);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-10));
            seeded++;
        }

        // The window, on the real blocker: the engine is not pinned.
        var browser = (BrowserWindow)context.Host.Ensure("browser");
        browser.CopyText = WalkClipboard.Record;
        var launch = Stopwatch.StartNew();
        OffscreenWindow.ShowInactive(browser);

        bool listed = false;
        bool readyAtListing = true;
        while (launch.ElapsedMilliseconds < 30000)
        {
            if (browser.ContentRoot is { IsLoaded: true, ActualWidth: > 0, ActualHeight: > 0 }
                && browser.TabOrderForReview.Count(browser.TabLineDrawnForReview) >= 1)
            {
                listed = true;
                readyAtListing = BrowserAdblock.Ready.IsCompleted;
                break;
            }
            await Task.Delay(5);
        }
        long listedMs = launch.ElapsedMilliseconds;

        // The refresh is in flight when the stand-in has seen its connection.
        var wait = Stopwatch.StartNew();
        while (Volatile.Read(ref connections) == 0 && wait.ElapsedMilliseconds < 20000) await Task.Delay(20);
        bool inFlight = Volatile.Read(ref connections) > 0;
        bool stillPending = !BrowserAdblock.Ready.IsCompleted;
        (int rules, long buildMs) = BrowserAdblock.LastBuild;

        WalkChecks.Write(folder, Check, listed && !readyAtListing && inFlight && stillPending,
            string.Create(CultureInfo.InvariantCulture,
                $"windowListedTab={listed} listedAfterMs={listedMs} loadFinishedAtListing={readyAtListing} refreshInFlight={inFlight} connections={Volatile.Read(ref connections)} loadStillPendingAfter={stillPending} engineBuiltFromSeededLists={rules > 0} rules={rules} buildMs={buildMs} seededLists={seeded} proxyRouted=True"));
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", Slug, "The window while the lists refresh", listed, 0));
    }
}
