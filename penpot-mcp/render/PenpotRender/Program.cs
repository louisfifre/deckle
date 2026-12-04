using System.IO.Pipes;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PenpotRender;

/// <summary>
/// The renderer of show_boards. It asks the MCP for a board, opens Penpot's render page in a WebView2
/// (the wasm engine, the editor's own), and sends back a PNG of the board. It holds no Penpot token:
/// the page's API calls are sent to the MCP, under the job, and the MCP adds the token.
/// It runs on win-serv in session 0, where an agent works at night; on a desktop where the window is
/// never shown, the page paints nothing (seen on 2026-12-04).
/// Usage: PenpotRender --mcp URL --penpot URL --root FILE [--token-pipe NAME]
///   --root is the public root certificate of Penpot's Caddy; the chain is checked against it here,
///   nothing is added to the machine's trust. The renderer token is read from the named pipe, or
///   from the first line of standard input: it is never written to disk.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string Arg(string name) =>
            args.SkipWhile(a => a != name).Skip(1).FirstOrDefault() ?? throw new ArgumentException($"{name} is required.");
        var mcp = new Uri(Arg("--mcp").TrimEnd('/') + "/");
        var penpot = new Uri(Arg("--penpot").TrimEnd('/') + "/");
        var root = X509CertificateLoader.LoadCertificateFromFile(Arg("--root"));
        var pipe = args.SkipWhile(a => a != "--token-pipe").Skip(1).FirstOrDefault();
        var token = pipe is null ? Console.In.ReadLine() : ReadFromPipe(pipe);
        if (string.IsNullOrWhiteSpace(token)) { Log("no token given"); return 2; }

        var handler = new SocketsHttpHandler
        {
            SslOptions = { RemoteCertificateValidationCallback = (_, cert, chain, errors) =>
                cert is not null && (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0 &&
                Trust.Chains(new X509Certificate2(cert), chain?.ChainElements.Select(e => e.Certificate), root) },
        };
        var http = new HttpClient(handler) { BaseAddress = mcp, Timeout = TimeSpan.FromSeconds(90) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());

        ApplicationConfiguration.Initialize();
        Application.Run(new RenderForm(http, mcp, penpot, root, token.Trim()));
        return 0;
    }

    private static string? ReadFromPipe(string name)
    {
        using var server = new NamedPipeServerStream(name, PipeDirection.In, 1);
        var wait = server.WaitForConnectionAsync();
        if (!wait.Wait(TimeSpan.FromMinutes(2))) return null;
        using var reader = new StreamReader(server);
        return reader.ReadLine();
    }

    public static void Log(string line) => Console.Error.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {line}");
}

internal static class Trust
{
    /// <summary>True when the certificate chains to the given root, through the given intermediates.</summary>
    public static bool Chains(X509Certificate2 leaf, IEnumerable<X509Certificate2>? intermediates, X509Certificate2 root)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        foreach (var c in intermediates ?? []) chain.ChainPolicy.ExtraStore.Add(c);
        return chain.Build(leaf);
    }
}

internal sealed class RenderForm : Form
{
    private const int MaxSide = 4096;
    private readonly HttpClient _http;
    private readonly Uri _mcp;
    private readonly Uri _penpot;
    private readonly X509Certificate2 _root;
    private readonly string _token;
    private readonly WebView2 _view = new() { Dock = DockStyle.Fill };
    private Guid? _job;

    public RenderForm(HttpClient http, Uri mcp, Uri penpot, X509Certificate2 root, string token)
    {
        _http = http; _mcp = mcp; _penpot = penpot; _root = root; _token = token;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-32000, -32000);
        ClientSize = new Size(1600, 1200);
        Controls.Add(_view);
    }

    protected override bool ShowWithoutActivation => true;

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            var options = new CoreWebView2EnvironmentOptions(
                "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-background-timer-throttling");
            var data = Path.Combine(AppContext.BaseDirectory, "webview-data");
            await _view.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, data, options));
            var core = _view.CoreWebView2;
            core.ServerCertificateErrorDetected += OnCertificateError;
            foreach (var route in Routes)
                core.AddWebResourceRequestedFilter(new Uri(_penpot, route).ToString() + "*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnRequest;
            await WorkAsync();
        }
        catch (Exception ex)
        {
            Program.Log($"stopped: {ex}");
        }
        Close();
    }

    private void OnCertificateError(object? sender, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        var cert = e.ServerCertificate;
        var intermediates = cert.PemEncodedIssuerCertificateChain.Select(pem => X509Certificate2.CreateFromPem(pem));
        var ok = e.ErrorStatus == CoreWebView2WebErrorStatus.CertificateIsInvalid
                 && Trust.Chains(cert.ToX509Certificate2(), intermediates, _root);
        e.Action = ok ? CoreWebView2ServerCertificateErrorAction.AlwaysAllow : CoreWebView2ServerCertificateErrorAction.Cancel;
        if (!ok) Program.Log($"certificate refused: {e.ErrorStatus} {e.RequestUri}");
    }

    private static readonly string[] Routes = ["api/", "assets/by-file-media-id/"];

    /// <summary>Every API call and every image of the render page goes to the MCP under the job; the MCP adds the Penpot token.</summary>
    private void OnRequest(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (_job is not Guid job) return;
        foreach (var route in Routes)
        {
            var from = new Uri(_penpot, route).ToString();
            if (!e.Request.Uri.StartsWith(from, StringComparison.Ordinal)) continue;
            e.Request.Uri = new Uri(_mcp, $"render/{job}/{route}").ToString() + e.Request.Uri[from.Length..];
            e.Request.Headers.SetHeader("Authorization", "Bearer " + _token);
            return;
        }
    }

    private async Task WorkAsync()
    {
        Program.Log("ready");
        while (!IsDisposed)
        {
            JsonObject? job;
            try
            {
                using var reply = await _http.GetAsync("render/next?wait=25");
                if (reply.StatusCode == HttpStatusCode.Unauthorized) { Program.Log("the MCP refused the renderer token"); return; }
                if (reply.StatusCode != HttpStatusCode.OK) continue;
                job = JsonNode.Parse(await reply.Content.ReadAsStringAsync())!.AsObject();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                Program.Log($"MCP unreachable: {ex.Message}");
                await Task.Delay(TimeSpan.FromSeconds(10));
                continue;
            }

            var id = Guid.Parse(job["id"]!.GetValue<string>());
            var started = DateTime.UtcNow;
            HttpContent content;
            try
            {
                var png = await RenderAsync(id, job);
                content = new ByteArrayContent(png) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } };
                Program.Log($"{job["board"]} rendered in {(DateTime.UtcNow - started).TotalSeconds:0.0} s, {png.Length} bytes");
            }
            catch (Exception ex)
            {
                content = new StringContent(ex.Message);
                Program.Log($"{job["board"]} failed: {ex.Message}");
            }
            finally
            {
                _job = null;
            }
            try { using var _ = await _http.PostAsync($"render/{id}/result", content); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { Program.Log($"result not sent: {ex.Message}"); }
        }
    }

    private async Task<byte[]> RenderAsync(Guid id, JsonObject job)
    {
        _job = id;
        var core = _view.CoreWebView2;
        var url = new Uri(_penpot, "render.html") +
                  $"?file-id={job["fileId"]}&page-id={job["pageId"]}&object-id={job["objectId"]}&route=objects&wasm=true&scale=1";
        var loaded = new TaskCompletionSource<bool>();
        void Done(object? s, CoreWebView2NavigationCompletedEventArgs a) => loaded.TrySetResult(a.IsSuccess);
        core.NavigationCompleted += Done;
        core.Navigate(url);
        try
        {
            if (!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(20))) throw new InvalidOperationException("the render page did not load");
        }
        finally
        {
            core.NavigationCompleted -= Done;
        }

        // The board's canvas, sized by the page to the board's bounds.
        double[]? box = null;
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            var found = await core.ExecuteScriptAsync(
                "(() => { const c = document.querySelector('canvas'); if (!c || document.fonts.status !== 'loaded') return null;" +
                " const r = c.getBoundingClientRect(); return r.width > 0 && r.height > 0 ? [r.left, r.top, r.width, r.height] : null; })()");
            if (found != "null") { box = JsonSerializer.Deserialize<double[]>(found); break; }
            var error = await core.ExecuteScriptAsync("document.body ? document.body.innerText.slice(0, 200) : ''");
            if (error.Contains("Unexpected error", StringComparison.Ordinal)) throw new InvalidOperationException($"the render page said {error}");
            await Task.Delay(200);
        }
        if (box is null) throw new InvalidOperationException("the render page showed no board within 20 s");

        var width = (int)Math.Ceiling(box[0] + box[2]);
        var height = (int)Math.Ceiling(box[1] + box[3]);
        if (width > MaxSide || height > MaxSide) throw new InvalidOperationException($"the board is {box[2]:0}×{box[3]:0}, larger than {MaxSide} px");
        if (width > ClientSize.Width || height > ClientSize.Height)
            ClientSize = new Size(Math.Max(width, ClientSize.Width), Math.Max(height, ClientSize.Height));

        // The canvas paints over several frames: take the image once two captures agree.
        var clip = new JsonObject { ["x"] = box[0], ["y"] = box[1], ["width"] = box[2], ["height"] = box[3], ["scale"] = 1 };
        var args = new JsonObject { ["format"] = "png", ["clip"] = clip, ["captureBeyondViewport"] = true }.ToJsonString();
        string? last = null;
        var settle = DateTime.UtcNow.AddSeconds(15);
        await Task.Delay(300);
        while (true)
        {
            var shot = JsonNode.Parse(await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", args))!["data"]!.GetValue<string>();
            if (DateTime.UtcNow > settle) return Convert.FromBase64String(shot);
            // An image of one color is a canvas not painted yet: two of them agreeing prove nothing.
            if (shot == last && !OneColor(Convert.FromBase64String(shot))) return Convert.FromBase64String(shot);
            last = shot;
            await Task.Delay(400);
        }
    }

    /// <summary>Whether every sampled pixel of the image is the same color.</summary>
    private static bool OneColor(byte[] png)
    {
        using var stream = new MemoryStream(png);
        using var image = new Bitmap(stream);
        var first = image.GetPixel(0, 0);
        const int Steps = 40;
        for (var i = 0; i < Steps; i++)
            for (var j = 0; j < Steps; j++)
                if (image.GetPixel(i * (image.Width - 1) / (Steps - 1), j * (image.Height - 1) / (Steps - 1)) != first) return false;
        return true;
    }
}
