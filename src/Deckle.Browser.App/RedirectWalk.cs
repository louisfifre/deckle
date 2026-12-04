using System.Net;
using System.Net.Sockets;
using System.Text;
using Deckle.Browser.Views;

namespace Deckle.Browser.App;

// The site button after a redirect, on local pages only. A server on the
// loopback address (TcpListener, port 0) answers /hop on 127.0.0.1 with a 302
// to http://localhost:<port>/landed.html. The site settings must name the site
// the page landed on (localhost), not the one the navigation started on, and
// the blocker switch must store its answer under that site, and the connection
// line must read the final address (http here: not secure).
internal static class RedirectWalk
{
    private const string Landed = "<!doctype html><html><head><meta charset=\"utf-8\"><title>landed</title></head><body>landed</body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        var failures = new List<string>();
        Task Note(string line) => File.AppendAllTextAsync(measures, line + Environment.NewLine);

        using var cancel = new CancellationTokenSource();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task server = ServeAsync(listener, port, cancel.Token);
        try
        {
            bool navigated = await browser.NavigateAsync(new Uri($"http://127.0.0.1:{port}/hop"));
            await Task.Delay(800);

            string title = browser.SiteSettingsTitleForReview;
            bool named = title == "localhost";
            await Note($"after a redirect the site settings name the site the page landed on (\"{title}\", expected localhost; navigated={navigated}): {(named ? "pass" : "FAIL")}");
            if (!named) failures.Add($"after a redirect the site settings named \"{title}\", localhost expected");

            string connection = browser.SiteConnectionTextForReview;
            bool notSecure = connection == "Connection is not secure";
            await Note($"after a redirect to a plain http page the site settings say \"{connection}\": {(notSecure ? "pass" : "FAIL")}");
            if (!notSecure) failures.Add($"after a redirect to an http page the site settings said \"{connection}\"");

            bool toggled = browser.ToggleSiteBlockerForReview();
            await Task.Delay(1000);
            bool underLanded = browser.BlockerOffForReview($"http://localhost:{port}/landed.html");
            bool underStart = browser.BlockerOffForReview($"http://127.0.0.1:{port}/hop");
            await Note($"the switch turned off stores localhost ({underLanded}) and not the first address ({underStart}): {(toggled && underLanded && !underStart ? "pass" : "FAIL")}");
            if (!toggled || !underLanded || underStart) failures.Add($"after a redirect the switch stored localhost={underLanded}, first address={underStart} (toggled {toggled})");
            if (toggled) browser.ToggleSiteBlockerForReview();
            await Task.Delay(500);
        }
        finally
        {
            cancel.Cancel();
            listener.Stop();
            try { await server; } catch (Exception) { }
        }

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));
    }

    private static async Task ServeAsync(TcpListener listener, int port, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(token); }
            catch (Exception) { return; }
            _ = Task.Run(() => AnswerAsync(client, port, token), token);
        }
    }

    private static async Task AnswerAsync(TcpClient client, int port, CancellationToken token)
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

                string[] parts = head.ToString().Split("\r\n")[0].Split(' ');
                string path = parts.Length >= 2 && parts[0] == "GET" ? parts[1] : "";
                string header;
                byte[] body = [];
                if (path == "/hop")
                    header = $"HTTP/1.1 302 Found\r\nLocation: http://localhost:{port}/landed.html\r\nContent-Length: 0\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n";
                else
                {
                    bool ok = path == "/landed.html";
                    body = Encoding.UTF8.GetBytes(ok ? Landed : "not found");
                    header = (ok ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found")
                        + $"\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\nCache-Control: no-store\r\n\r\n";
                }
                await stream.WriteAsync(Encoding.ASCII.GetBytes(header), token);
                await stream.WriteAsync(body, token);
                await stream.FlushAsync(token);
            }
            catch (Exception) { }
        }
    }
}
