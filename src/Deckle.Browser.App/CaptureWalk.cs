using System.Buffers.Binary;
using System.Diagnostics;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;

namespace Deckle.Browser.App;

// Capturing the page, on a local page taller than the window (the virtual host
// browser.test mapped to the walk's pages folder; nothing leaves the machine).
//
// The save dialog is the window's seam (PickCaptureFile): the walk gives a path
// of its own output folder, so no dialog shows and no file lands outside it. The
// walk captures the page to PNG (its height read in the header: the whole page,
// not the window's part), to WebP (the RIFF/WEBP header) and to PDF (the %PDF
// header), then presses the capture button through its automation peer and checks
// a file came. Ctrl+Shift+S is a key and no real key is pressed: the command the
// shortcut runs (RunShortcut) is what the walk runs, as the other walks say.
internal static class CaptureWalk
{
    /// <summary>The target's name on the command line.</summary>
    public const string Slug = "capture";

    private const string Host = "browser.test";
    private const int PageHeight = 3000;

    private static readonly string TallPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Capture subject</title></head>"
        + "<body style=\"margin:0;font-family:Segoe UI,sans-serif\">"
        + $"<div style=\"height:{PageHeight}px;background:linear-gradient(#154360,#7d3c98);color:#fff;padding:48px;box-sizing:border-box\">"
        + "<h1>A page taller than the window</h1></div></body></html>";

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        string captures = Path.Combine(context.OutputFolder, "captures");
        Directory.CreateDirectory(pages);
        Directory.CreateDirectory(captures);
        await File.WriteAllTextAsync(Path.Combine(pages, "tall.html"), TallPage);
        browser.MapVirtualHost(Host, pages);
        if (!await browser.NavigateAsync(new Uri($"https://{Host}/tall.html")))
            throw new InvalidOperationException("capture: the tall page did not load");
        await Task.Delay(500);

        var failures = new List<string>();
        void Record(string name, bool pass, string detail)
        {
            File.AppendAllText(measures, $"capture {name}: {(pass ? "pass" : "FAIL")} ({detail}){Environment.NewLine}");
            if (!pass) failures.Add($"{name}: {detail}");
        }

        var asked = new List<string>();
        string? next = null;
        Func<string, Task<string?>> original = browser.PickCaptureFile;
        browser.PickCaptureFile = suggested =>
        {
            asked.Add(suggested);
            return Task.FromResult(next);
        };
        try
        {
            double windowHeight = browser.PageHeightForReview;

            // PNG: the file exists and its picture is the whole page, not the window's part.
            string png = Path.Combine(captures, "page.png");
            next = png;
            await browser.CapturePageAsync();
            byte[] head = ReadHead(png, 24);
            int height = head.Length >= 24 && head.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
                ? BinaryPrimitives.ReadInt32BigEndian(head.AsSpan(20, 4)) : -1;
            Record("png", height >= PageHeight && height > windowHeight,
                $"image height {height}; page {PageHeight}; window's page {windowHeight:0}; notice \"{browser.CaptureNoticeForReview}\"");
            Record("png-name-suggested", asked.Count == 1 && asked[0].Length > 0 && asked[0].IndexOfAny(Path.GetInvalidFileNameChars()) < 0,
                $"{asked.Count} asked");

            // WebP: a RIFF container of the WEBP kind.
            string webp = Path.Combine(captures, "page.webp");
            next = webp;
            await browser.CapturePageAsync();
            head = ReadHead(webp, 12);
            Record("webp", head.Length >= 12 && head.AsSpan(0, 4).SequenceEqual("RIFF"u8) && head.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                $"{head.Length} bytes read");

            // PDF.
            string pdf = Path.Combine(captures, "page.pdf");
            next = pdf;
            await browser.CapturePageAsync();
            head = ReadHead(pdf, 4);
            Record("pdf", head.Length >= 4 && head.AsSpan(0, 4).SequenceEqual("%PDF"u8), $"{head.Length} bytes read");

            // A cancelled dialog writes nothing.
            string cancelled = Path.Combine(captures, "cancelled.png");
            next = null;
            await browser.CapturePageAsync();
            Record("cancel-writes-nothing", !File.Exists(cancelled) && asked.Count == 4, $"{asked.Count} asked");

            // The button, through its automation peer: a file comes.
            string byButton = Path.Combine(captures, "button.png");
            next = byButton;
            bool invoked = browser.ClickCaptureForReview();
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 15000 && (!File.Exists(byButton) || new FileInfo(byButton).Length == 0)) await Task.Delay(50);
            Record("button", invoked && File.Exists(byButton) && new FileInfo(byButton).Length > 0,
                $"invoked={invoked}; {clock.ElapsedMilliseconds} ms");

            // The shortcut's command, via its handler.
            string byKey = Path.Combine(captures, "key.png");
            next = byKey;
            browser.RunShortcut(ShortcutCommand.CapturePage);
            clock.Restart();
            while (clock.ElapsedMilliseconds < 15000 && (!File.Exists(byKey) || new FileInfo(byKey).Length == 0)) await Task.Delay(50);
            Record("shortcut-via-handler", File.Exists(byKey) && new FileInfo(byKey).Length > 0, $"{clock.ElapsedMilliseconds} ms");
        }
        finally
        {
            browser.PickCaptureFile = original;
            browser.DismissCaptureNoticeForReview();
        }

        if (failures.Count > 0) throw new InvalidOperationException("capture: " + string.Join("; ", failures));
    }

    private static byte[] ReadHead(string path, int count)
    {
        if (!File.Exists(path)) return [];
        using FileStream stream = File.OpenRead(path);
        byte[] buffer = new byte[count];
        int read = stream.Read(buffer, 0, count);
        return buffer[..read];
    }
}
