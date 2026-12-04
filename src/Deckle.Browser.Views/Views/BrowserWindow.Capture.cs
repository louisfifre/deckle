using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Deckle.Browser.Views;

// ─── Browser window: capturing the page ──────────────────────────────────────
//
// Ctrl+Shift+S and the capture button save the whole page, beyond the visible
// part (Louis, 2026-12-04). The format is chosen in the save dialog: PNG (the
// default), WebP or PDF. The pure rules (the suggested name, the method of an
// extension) are PageCapture in the domain.
//
// Images: the DevTools method Page.captureScreenshot, with captureBeyondViewport
// and fromSurface. Without a clip it captures the viewport only, so the clip is
// the page's whole content size (Page.getLayoutMetrics), as Puppeteer's full-page
// screenshot does. The protocol's documentation gives `quality` (0 to 100) for
// jpeg and webp only and has no lossless switch: quality 100 stays lossy in
// Chromium, so it is not sent, and WebP is what the engine's default makes it. A
// page too tall for one image makes the method fail or return nothing: the
// visible part is saved instead and the confirmation says so, never a silent loss.
//
// PDF: CoreWebView2.PrintToPdfAsync, background graphics on.
//
// The dialog goes through a seam (PickCaptureFile), as the presenter switch does
// (BrowserWindow.FullScreen): the self-check gives a path of its own output folder.
// Neither the address nor the title of the page is logged, only the gesture.
public sealed partial class BrowserWindow
{
    private Flyout? _captureFlyout;

    /// <summary>What the confirmation of the last capture said, for the self-check; empty before any.</summary>
    public string CaptureNoticeForReview { get; private set; } = "";

    /// <summary>Asks where to save a capture: given the suggested name without extension, returns the chosen
    /// path (its extension is the format), null when cancelled. The self-check replaces it.</summary>
    public Func<string, Task<string?>> PickCaptureFile { get; set; }

    private async Task<string?> PickCaptureFileOnScreenAsync(string suggestedName)
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = suggestedName,
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
        };
        picker.FileTypeChoices.Add(BrowserText.Get("Capture_PngType"), [".png"]);
        picker.FileTypeChoices.Add(BrowserText.Get("Capture_WebpType"), [".webp"]);
        picker.FileTypeChoices.Add(BrowserText.Get("Capture_PdfType"), [".pdf"]);
        InitializeWithWindow.Initialize(picker, _hwnd);
        StorageFile? file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    /// <summary>Captures the shown page and saves it where the person chooses; nothing happens when the dialog is cancelled.</summary>
    public async Task CapturePageAsync()
    {
        using var gesture = new GestureScope(BrowserGesture.CapturePage);
        if (ShownCore is not { } core)
        {
            gesture.Outcome = "refused";
            return;
        }
        try
        {
            Uri.TryCreate(core.Source, UriKind.Absolute, out Uri? source);
            string? path = await PickCaptureFile(PageCapture.SuggestedName(SiteName.Display(source), DateTime.Now));
            if (path is null || PageCapture.FormatOf(Path.GetExtension(path)) is not { } format)
            {
                gesture.Outcome = "refused";
                return;
            }

            bool wholePage = true;
            if (PageCapture.MethodOf(format) == CaptureMethod.PrintToPdf) await SavePdfAsync(core, path);
            else wholePage = await SaveScreenshotAsync(core, PageCapture.ScreenshotFormatName(format)!, path);
            ShowCaptureNotice(BrowserText.Get(wholePage ? "Capture_Saved" : "Capture_SavedVisible"), path);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            gesture.Outcome = "failed";
            ShowCaptureNotice(BrowserText.Get("Capture_Failed"), null);
        }
    }

    // True when the whole page was captured, false when only the visible part could be.
    private static async Task<bool> SaveScreenshotAsync(CoreWebView2 core, string format, string path)
    {
        byte[]? image = null;
        try
        {
            string metrics = await core.CallDevToolsProtocolMethodAsync("Page.getLayoutMetrics", "{}");
            using JsonDocument layout = JsonDocument.Parse(metrics);
            JsonElement size = layout.RootElement.GetProperty("cssContentSize");
            double width = Math.Ceiling(size.GetProperty("width").GetDouble());
            double height = Math.Ceiling(size.GetProperty("height").GetDouble());
            string whole = JsonSerializer.Serialize(new
            {
                format,
                captureBeyondViewport = true,
                fromSurface = true,
                clip = new { x = 0, y = 0, width, height, scale = 1 },
            });
            image = await ScreenshotBytesAsync(core, whole);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or JsonException or KeyNotFoundException or FormatException)
        {
            // Too tall for the engine, or no layout to measure: the visible part below.
        }
        bool wholePage = image is { Length: > 0 };
        image = wholePage ? image : await ScreenshotBytesAsync(core, JsonSerializer.Serialize(new { format, fromSurface = true }));
        if (image is not { Length: > 0 }) throw new InvalidOperationException("The engine returned no image.");
        await File.WriteAllBytesAsync(path, image);
        return wholePage;
    }

    private static async Task<byte[]?> ScreenshotBytesAsync(CoreWebView2 core, string parameters)
    {
        string reply = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", parameters);
        using JsonDocument document = JsonDocument.Parse(reply);
        string? data = document.RootElement.TryGetProperty("data", out JsonElement element) ? element.GetString() : null;
        return string.IsNullOrEmpty(data) ? null : Convert.FromBase64String(data);
    }

    // The engine's own print to PDF, background colours and images kept (a page
    // printed without them loses its look).
    private static async Task SavePdfAsync(CoreWebView2 core, string path)
    {
        CoreWebView2PrintSettings settings = core.Environment.CreatePrintSettings();
        settings.ShouldPrintBackgrounds = true;
        if (!await core.PrintToPdfAsync(path, settings)) throw new InvalidOperationException("The engine could not print the page.");
    }

    // ── The confirmation ─────────────────────────────────────────────────

    // A small flyout at the capture button, with an action that shows the file
    // in Explorer (a file is never opened by the browser). A failure has no action.
    private void ShowCaptureNotice(string message, string? path)
    {
        CaptureNoticeForReview = message;
        var content = new StackPanel { Spacing = 8, MaxWidth = 320 };
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.WrapWholeWords });
        if (path is not null)
        {
            var open = new Button { Content = BrowserText.Get("Capture_OpenFolder") };
            open.Click += (_, _) =>
            {
                var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
                start.ArgumentList.Add($"/select,{path}");
                try { Process.Start(start)?.Dispose(); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            };
            content.Children.Add(open);
        }
        _captureFlyout?.Hide();
        _captureFlyout = new Flyout { Content = content };
        _captureFlyout.ShowAt(CaptureAnchor);
    }

    // The button when the row shows it; in full screen the panel is gone and the page card stands in.
    /// <summary>The height of the page's area, in device-independent pixels.</summary>
    public double PageHeightForReview => PageHost.ActualHeight;

    /// <summary>Closes the confirmation, so it does not stay over what the walk does next.</summary>
    public void DismissCaptureNoticeForReview() => _captureFlyout?.Hide();

    private FrameworkElement CaptureAnchor =>
        CaptureButton.IsLoaded && CaptureButton.ActualWidth > 0 && Nav.IsPaneVisible ? CaptureButton : PageCard;
}
