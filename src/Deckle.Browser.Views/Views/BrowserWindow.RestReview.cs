using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    public async Task<(int[] ProcessIds, int OtherFrames)> SiteProcessesForReviewAsync(Guid id)
    {
        if (!_byId.TryGetValue(id, out PanelItem? panel) || panel.View?.CoreWebView2 is not { } core) return ([], 0);
        CoreWebView2Environment environment = await EnvironmentAsync();
        uint frame = core.FrameId;
        var ids = new List<int>();
        int others = 0;
        foreach (CoreWebView2ProcessExtendedInfo info in await environment.GetProcessExtendedInfosAsync())
        {
            if (info.ProcessInfo.Kind != CoreWebView2ProcessKind.Renderer) continue;
            bool holds = false;
            int frames = 0;
            foreach (CoreWebView2FrameInfo associated in info.AssociatedFrameInfos)
            {
                frames++;
                if (associated.FrameId == frame) holds = true;
            }
            if (!holds) continue;
            ids.Add(info.ProcessInfo.ProcessId);
            others += frames - 1;
        }
        return ([.. ids], others);
    }
}
