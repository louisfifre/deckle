using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public enum ReaderState
{
    None,
    Available,
    Reading,
}

public sealed partial class BrowserWindow
{
    private bool _readerBusy;

    private static readonly Lazy<string> ProbeScript = new(() =>
        "(function(){var module;" + ReadEmbedded("Readability-readerable.js")
        + "\n;return document.documentElement.hasAttribute('" + ReaderDocument.Marker + "')?'reading':(isProbablyReaderable(document)?'available':'none');})()");

    private static readonly Lazy<string> ExtractScript = new(() =>
        "(function(){var module;" + ReadEmbedded("Readability.js")
        + "\n;var a=new Readability(document.cloneNode(true)).parse();return a?{title:a.title||document.title||'',byline:a.byline||'',content:a.content||''}:null;})()");

    private static string ReadEmbedded(string name)
    {
        using Stream stream = typeof(BrowserWindow).Assembly.GetManifestResourceStream("Deckle.Browser.Views." + name)
            ?? throw new InvalidOperationException("The reader script is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ShowScript(string html) =>
        "(function(){document.open();document.write(" + JsonSerializer.Serialize(html) + ");document.close();delete window.__deckleTypedTake;" + TypedScript + ";"
        + "var s=document.querySelector('style');if(s){var c=new CSSStyleSheet();c.replaceSync(s.textContent);document.adoptedStyleSheets=[c];}window.scrollTo(0,0);return 0;})()";

    private void ProbeReader(PanelItem panel, CoreWebView2 core) => _ = ProbeReaderAsync(panel, core);

    private async Task ProbeReaderAsync(PanelItem panel, CoreWebView2 core)
    {
        ReaderState state = ReaderState.None;
        try
        {
            string answer = JsonSerializer.Deserialize<string>(await core.ExecuteScriptAsync(ProbeScript.Value)) ?? "none";
            state = answer switch { "reading" => ReaderState.Reading, "available" => ReaderState.Available, _ => ReaderState.None };
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or JsonException or ObjectDisposedException)
        {
        }
        SetReader(panel, state);
    }

    private async Task ToggleReaderAsync()
    {
        if (_readerBusy || _app is not null || _shown is not { } panel || panel.View?.CoreWebView2 is not { } core) return;
        _readerBusy = true;
        using var gesture = new GestureScope(BrowserGesture.ReaderView);
        try
        {
            if (panel.Reader == ReaderState.Reading)
            {
                LeaveReader(panel, core);
                return;
            }
            string raw = await core.ExecuteScriptAsync(ExtractScript.Value);
            if (raw == "null")
            {
                gesture.Outcome = "refused";
                return;
            }
            using JsonDocument article = JsonDocument.Parse(raw);
            JsonElement root = article.RootElement;
            string html = ReaderDocument.Build(
                root.GetProperty("title").GetString() ?? "",
                root.GetProperty("byline").GetString(),
                root.GetProperty("content").GetString() ?? "");
            await core.ExecuteScriptAsync(ShowScript(html));
            SetReader(panel, ReaderState.Reading);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or JsonException or KeyNotFoundException or ObjectDisposedException)
        {
            gesture.Outcome = "failed";
        }
        finally
        {
            _readerBusy = false;
        }
    }

    private void SetReader(PanelItem panel, ReaderState state)
    {
        panel.Reader = state;
        if (_shown == panel) UpdateReaderButton();
    }

    private void UpdateReaderButton() =>
        ReaderButton.Visibility = _app is null && _shown is { Reader: not ReaderState.None } ? Visibility.Visible : Visibility.Collapsed;

    private void OnReaderClick(object sender, RoutedEventArgs e) => _ = ToggleReaderAsync();

    private void LeaveReader(PanelItem panel, CoreWebView2 core)
    {
        SetReader(panel, ReaderState.None);
        core.Reload();
    }

    public bool ReaderButtonShownForReview => ReaderButton.Visibility == Visibility.Visible;

    public bool ReaderReadingForReview => _shown?.Reader == ReaderState.Reading;

    public bool ClickReaderForReview() => InvokeByAutomation(ReaderButton);

    public async Task<bool> ProbeReaderForReviewAsync()
    {
        if (_shown is not { } panel || panel.View?.CoreWebView2 is not { } core) return false;
        await ProbeReaderAsync(panel, core);
        return panel.Reader != ReaderState.None;
    }

    public async Task WaitForReaderIdleForReview()
    {
        while (_readerBusy) await Task.Delay(20);
    }
}
