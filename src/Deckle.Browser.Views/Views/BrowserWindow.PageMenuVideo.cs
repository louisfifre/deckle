using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Deckle.Browser.Views;

// ─── Browser window: the video entries of the page menu ──────────────────────
//
// A right click on a video adds Loop, Show controls, Save video frame as, Copy
// video frame and Picture in picture to the menu (PageMenu). The engine says a
// video was reached, not which one: a script registered on every page before
// its first document (VideoMarkScript) listens, in the capture phase, to
// 'contextmenu' and puts a data attribute on the video under the pointer, taking
// it off the previous one. The entries then read and act on that video.
//
// What reaches only the top document: the script of the window runs in the main
// frame, so a video inside a frame of another origin cannot be found by it, and
// its menu has the page's entries alone (ReadMarkedVideoAsync finds none).
// A video in a shadow tree is not found either (querySelector does not cross
// it). Both are the cases where the attribute is not there to be read.
//
// Loop and Show controls are switches (SwitchMenuItem) that show the video's
// state as read before the menu shows. Picture in picture runs the card's
// script on that video, as a user gesture (the engine refuses a request no
// gesture made). The frame is the video's rectangle captured by the engine's
// own DevTools method Page.captureScreenshot, so it is what the person sees
// (the frame as composited, with the page's zoom), saved as PNG or put on the
// clipboard as a bitmap.
public sealed partial class BrowserWindow
{
    private const string MarkAttribute = "data-deckle-video";

    // A capture-phase listener, in every frame of every page. It looks at the element under the pointer and, as
    // a page's own overlay can sit over the video (a player's controls), at the elements stacked there.
    private const string VideoMarkScript =
        "(function(){try{var A='" + MarkAttribute + "';"
        + "addEventListener('contextmenu',function(e){try{"
        + "var old=document.querySelector('video['+A+']');if(old)old.removeAttribute(A);"
        + "var v=null;var path=e.composedPath?e.composedPath():[];"
        + "for(var i=0;i<path.length&&!v;i++){if(path[i] instanceof HTMLVideoElement)v=path[i];}"
        + "if(!v&&document.elementsFromPoint){var at=document.elementsFromPoint(e.clientX,e.clientY);"
        + "for(var j=0;j<at.length&&!v;j++){if(at[j] instanceof HTMLVideoElement)v=at[j];}}"
        + "if(v)v.setAttribute(A,'1');}catch(x){}},true);}catch(x){}})();";

    private const string MarkedVideo = "document.querySelector('video[" + MarkAttribute + "]')";

    private const string ReadVideoScript =
        "(function(){var v=" + MarkedVideo + ";return v?{loop:v.loop,controls:v.controls}:null;})()";

    // The video's visible rectangle in the page's coordinates (the capture's clip is in them: the viewport's
    // offset is added), in CSS pixels. The scale stays 1: the engine gives the image the display's pixels
    // itself (seen at 200 %: a clip scale of 2 made an image four times the video's area).
    private const string VideoRectScript =
        "(function(){var v=" + MarkedVideo + ";if(!v)return null;var r=v.getBoundingClientRect();"
        + "var x0=Math.max(r.left,0),y0=Math.max(r.top,0),x1=Math.min(r.right,innerWidth),y1=Math.min(r.bottom,innerHeight);"
        + "if(x1-x0<1||y1-y0<1)return null;var vv=window.visualViewport;"
        + "return {x:x0+(vv?vv.pageLeft:scrollX),y:y0+(vv?vv.pageTop:scrollY),width:x1-x0,height:y1-y0,scale:1};})()";

    /// <summary>What the page's video says of its two settings when the menu opens.</summary>
    private sealed record VideoState(bool Loop, bool Controls);

    // The video the right click reached, null when the top document has none marked.
    private static async Task<VideoState?> ReadMarkedVideoAsync(CoreWebView2 core)
    {
        string json = await core.ExecuteScriptAsync(ReadVideoScript);
        if (json == "null") return null;
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        return new VideoState(root.GetProperty("loop").GetBoolean(), root.GetProperty("controls").GetBoolean());
    }

    // Loop and Show controls flip the property of the marked video.
    private static async Task ToggleMarkedVideoAsync(CoreWebView2 core, string property, BrowserGesture kind)
    {
        using var gesture = new GestureScope(kind);
        try
        {
            await core.ExecuteScriptAsync($"(function(){{var v={MarkedVideo};if(v)v.{property}=!v.{property};}})()");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            gesture.Outcome = "refused";
        }
    }

    private static async Task PictureInPictureOfMarkedVideoAsync(CoreWebView2 core)
    {
        using var gesture = new GestureScope(BrowserGesture.VideoPictureInPicture);
        try
        {
            string script = JsonSerializer.Serialize(PictureInPictureFor(MarkedVideo));
            await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                $"{{\"expression\":{script},\"userGesture\":true,\"awaitPromise\":false}}");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            gesture.Outcome = "refused";
        }
    }

    // The marked video's rectangle as a PNG, null when there is none to capture (it left the page, or it is
    // out of the viewport).
    private static async Task<byte[]?> CaptureVideoFrameAsync(CoreWebView2 core)
    {
        string rect = await core.ExecuteScriptAsync(VideoRectScript);
        if (rect == "null") return null;
        string result = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot",
            $"{{\"format\":\"png\",\"clip\":{rect}}}");
        using JsonDocument document = JsonDocument.Parse(result);
        return Convert.FromBase64String(document.RootElement.GetProperty("data").GetString() ?? "");
    }

    // Save video frame as: the save dialog, PNG, named for the site and the time. The frame is captured first,
    // so a person who cancels waited for nothing.
    private async Task SaveVideoFrameAsync(CoreWebView2 core)
    {
        using var gesture = new GestureScope(BrowserGesture.VideoSaveFrame);
        try
        {
            if (await CaptureVideoFrameAsync(core) is not { } png)
            {
                gesture.Outcome = "refused";
                return;
            }
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.PicturesLibrary,
                SuggestedFileName = VideoFrame.FileName(Uri.TryCreate(core.Source, UriKind.Absolute, out Uri? page) ? page : null, DateTime.Now),
            };
            picker.FileTypeChoices.Add(BrowserText.Get("VideoFrame_PngType"), [".png"]);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
            if (await picker.PickSaveFileAsync() is not { } file)
            {
                gesture.Outcome = "cancelled";
                return;
            }
            await FileIO.WriteBytesAsync(file, png);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException
                                       or ObjectDisposedException or IOException or UnauthorizedAccessException)
        {
            gesture.Outcome = "failed";
        }
    }

    // Copy video frame: the same image, on the clipboard as a bitmap.
    private async Task CopyVideoFrameAsync(CoreWebView2 core)
    {
        using var gesture = new GestureScope(BrowserGesture.VideoCopyFrame);
        try
        {
            if (await CaptureVideoFrameAsync(core) is not { } png)
            {
                gesture.Outcome = "refused";
                return;
            }
            var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(png);
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            var package = new DataPackage();
            package.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream));
            Clipboard.SetContent(package);
            Clipboard.Flush();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            // Another app holds the clipboard open, or the page is gone: nothing is copied.
            gesture.Outcome = "failed";
        }
    }

    // ── What the walk reads ──────────────────────────────────────────────────

    /// <summary>The frame of the marked video as the menu's two entries capture it (a PNG), null when there is
    /// none. No dialog and no clipboard: the walk reads the image itself.</summary>
    public Task<byte[]?> CaptureVideoFrameForReviewAsync() =>
        ShownCore is { } core ? CaptureVideoFrameAsync(core) : Task.FromResult<byte[]?>(null);
}
