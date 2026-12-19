using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private Flyout? _captureFlyout;

    public string CaptureNoticeForReview { get; private set; } = "";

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

    private static async Task SavePdfAsync(CoreWebView2 core, string path)
    {
        CoreWebView2PrintSettings settings = core.Environment.CreatePrintSettings();
        settings.ShouldPrintBackgrounds = true;
        if (!await core.PrintToPdfAsync(path, settings)) throw new InvalidOperationException("The engine could not print the page.");
    }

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

    public double PageHeightForReview => PageHost.ActualHeight;

    public void DismissCaptureNoticeForReview() => _captureFlyout?.Hide();

    private FrameworkElement CaptureAnchor =>
        CaptureButton.IsLoaded && CaptureButton.ActualWidth > 0 && Nav.IsPaneVisible ? CaptureButton : PageCard;
}
