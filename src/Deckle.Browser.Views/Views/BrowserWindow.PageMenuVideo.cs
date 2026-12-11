using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private const string MarkAttribute = "data-deckle-video";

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

    private const string VideoRectScript =
        "(function(){var v=" + MarkedVideo + ";if(!v)return null;var r=v.getBoundingClientRect();"
        + "var x0=Math.max(r.left,0),y0=Math.max(r.top,0),x1=Math.min(r.right,innerWidth),y1=Math.min(r.bottom,innerHeight);"
        + "if(x1-x0<1||y1-y0<1)return null;var vv=window.visualViewport;"
        + "return {x:x0+(vv?vv.pageLeft:scrollX),y:y0+(vv?vv.pageTop:scrollY),width:x1-x0,height:y1-y0,scale:1};})()";

    private sealed record VideoState(bool Loop, bool Controls);

    private static async Task<VideoState?> ReadMarkedVideoAsync(CoreWebView2 core)
    {
        string json = await core.ExecuteScriptAsync(ReadVideoScript);
        if (json == "null") return null;
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        return new VideoState(root.GetProperty("loop").GetBoolean(), root.GetProperty("controls").GetBoolean());
    }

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

    private static async Task<byte[]?> CaptureVideoFrameAsync(CoreWebView2 core)
    {
        string rect = await core.ExecuteScriptAsync(VideoRectScript);
        if (rect == "null") return null;
        string result = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot",
            $"{{\"format\":\"png\",\"clip\":{rect}}}");
        using JsonDocument document = JsonDocument.Parse(result);
        return Convert.FromBase64String(document.RootElement.GetProperty("data").GetString() ?? "");
    }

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
            gesture.Outcome = "failed";
        }
    }

    public Task<byte[]?> CaptureVideoFrameForReviewAsync() =>
        ShownCore is { } core ? CaptureVideoFrameAsync(core) : Task.FromResult<byte[]?>(null);
}
