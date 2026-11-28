using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: what the rest walk reads ────────────────────────────────
//
// Read only (RestWalk): which engine processes hold a site's page. Numbers
// only; no address, no title leaves this member.
public sealed partial class BrowserWindow
{
    /// <summary>The engine's own processes that hold the item's top-level page (the renderer of the
    /// site, by the engine's list of the frames each process holds), and how many other frames those
    /// same processes hold (nonzero when the site shares its process). Empty when the item has no
    /// web view or the engine lists no process for its page.</summary>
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
