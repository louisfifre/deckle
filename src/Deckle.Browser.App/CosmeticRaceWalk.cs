using System.Net;
using System.Net.Sockets;
using System.Text;
using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// WebView2 requests to a host mapped by SetVirtualHostNameToFolderMapping never reach WebResourceRequested
internal static class CosmeticRaceWalk
{
    private const int Loads = 20;
    private const int CachedLoads = 10;
    private const int HiddenWithinMs = 1000;
    private const double HeldAfterMs = 250;

    private const string Page =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>race</title></head><body>"
        + "<div class=\"walk-ad\" style=\"height:40px\">ad</div>"
        + "<script>window.__adHiddenAtParse = getComputedStyle(document.querySelector('.walk-ad')).display === 'none';</script>"
        + "</body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        var failures = new List<string>();

        using var cancel = new CancellationTokenSource();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task server = ServeAsync(listener, cancel.Token);
        try
        {
            await LoadAsync(measures, failures, browser, port);
            await LoadCachedFromBlankAsync(measures, failures, browser, port);
        }
        finally
        {
            cancel.Cancel();
            listener.Stop();
            try { await server; } catch (Exception) { }
        }

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private static async Task LoadAsync(string measures, List<string> failures, BrowserWindow browser, int port)
    {
        int held = 0, missedByShell = 0, missedByPage = 0, unread = 0;
        double slowestFirstByteMs = 0;
        for (int n = 1; n <= Loads; n++)
        {
            bool byShell = n % 2 == 1;
            bool ready;
            if (byShell)
            {
                ready = await browser.NavigateAsync(new Uri($"http://127.0.0.1:{port}/race.html?n={n}"));
            }
            else
            {
                await browser.ExecuteScriptAsync($"location.href='/race.html?n={n}'");
                ready = await WaitForLoadAsync(browser, n);
            }

            string hidden = await browser.ExecuteScriptAsync("window.__adHiddenAtParse");
            string firstByte = await browser.ExecuteScriptAsync("(performance.getEntriesByType('navigation')[0]||{}).responseStart||-1");
            if (double.TryParse(firstByte, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ms))
                slowestFirstByteMs = Math.Max(slowestFirstByteMs, ms);
            if (ready && hidden == "true") held++;
            else if (!ready || hidden != "false")
            {
                unread++;
                if (byShell) missedByShell++; else missedByPage++;
            }
            else if (byShell) missedByShell++;
            else missedByPage++;
        }

        bool pass = held == Loads;
        bool notHeld = slowestFirstByteMs < HeldAfterMs;
        await File.AppendAllTextAsync(measures,
            $"cosmetic race: the hide rule held before the page's first script on {held} of {Loads} loads (10 by the shell, 10 by the page): {(pass ? "pass" : "FAIL")}"
            + (pass ? "" : $" (missed by the shell {missedByShell}, by the page {missedByPage}, unread {unread})")
            + Environment.NewLine
            + $"a page's document is never held for its cosmetic script: slowest first byte {slowestFirstByteMs:0} ms of {Loads} loads (under {HeldAfterMs:0} ms expected): {(notHeld ? "pass" : "FAIL")}"
            + Environment.NewLine);
        if (!pass) failures.Add($"the hide rule held on {held} of {Loads} loads (missed: shell {missedByShell}, page {missedByPage})");
        if (!notHeld) failures.Add($"a document's first byte came {slowestFirstByteMs:0} ms after its start: its request was held");
    }

    private static async Task LoadCachedFromBlankAsync(string measures, List<string> failures, BrowserWindow browser, int port)
    {
        var page = new Uri($"http://127.0.0.1:{port}/cached.html");
        await browser.NavigateAsync(page);
        int hiddenAfterLoad = 0, hiddenAtParse = 0;
        double slowestHiddenMs = 0;
        for (int n = 1; n <= CachedLoads; n++)
        {
            await browser.NavigateAsync(new Uri("about:blank"));
            bool ready = await browser.NavigateAsync(page);
            string after = "false";
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < HiddenWithinMs
                && (after = await browser.ExecuteScriptAsync("getComputedStyle(document.querySelector('.walk-ad')).display==='none'")) != "true")
                await Task.Delay(20);
            if (after == "true") slowestHiddenMs = Math.Max(slowestHiddenMs, waited.Elapsed.TotalMilliseconds);
            string atParse = await browser.ExecuteScriptAsync("window.__adHiddenAtParse");
            if (ready && after == "true") hiddenAfterLoad++;
            if (atParse == "true") hiddenAtParse++;
        }

        bool pass = hiddenAfterLoad == CachedLoads;
        await File.AppendAllTextAsync(measures,
            $"a cached page opened from about:blank gets its cosmetic hiding: hidden within {HiddenWithinMs} ms of its load on {hiddenAfterLoad} of {CachedLoads} loads (slowest {slowestHiddenMs:0} ms): {(pass ? "pass" : "FAIL")}"
            + $" (already hidden at its first script on {hiddenAtParse}, noted)" + Environment.NewLine);
        if (!pass) failures.Add($"a cached page opened from about:blank was hidden on {hiddenAfterLoad} of {CachedLoads} loads");
    }

    private static async Task ServeAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(token); }
            catch (Exception) { return; }
            _ = Task.Run(() => AnswerAsync(client, token), token);
        }
    }

    private static async Task AnswerAsync(TcpClient client, CancellationToken token)
    {
        using (client)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                var head = new StringBuilder();
                byte[] buffer = new byte[2048];
                while (!head.ToString().Contains("\r\n\r\n", StringComparison.Ordinal) && head.Length < 16384)
                {
                    int read = await stream.ReadAsync(buffer, token);
                    if (read == 0) break;
                    head.Append(Encoding.ASCII.GetString(buffer, 0, read));
                }

                string line = head.ToString().Split("\r\n")[0];
                string[] parts = line.Split(' ');
                bool cached = parts.Length >= 2 && parts[0] == "GET" && parts[1] == "/cached.html";
                bool ok = cached || (parts.Length >= 2 && parts[0] == "GET"
                    && (parts[1] == "/race.html" || parts[1].StartsWith("/race.html?", StringComparison.Ordinal)));
                byte[] body = ok ? Encoding.UTF8.GetBytes(Page) : Encoding.UTF8.GetBytes("not found");
                string header = (ok ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found") + "\r\n"
                    + (ok ? "Content-Type: text/html; charset=utf-8" : "Content-Type: text/plain; charset=utf-8") + "\r\n"
                    + $"Content-Length: {body.Length}\r\nConnection: close\r\nCache-Control: {(cached ? "max-age=3600" : "no-store")}\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header), token);
                await stream.WriteAsync(body, token);
                await stream.FlushAsync(token);
            }
            catch (Exception) { }
        }
    }

    private static async Task<bool> WaitForLoadAsync(BrowserWindow browser, int n)
    {
        string script = $"(location.search==='?n={n}'&&document.readyState==='complete')";
        DateTime limit = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < limit)
        {
            if (await browser.ExecuteScriptAsync(script) == "true") return true;
            await Task.Delay(15);
        }
        return false;
    }
}
