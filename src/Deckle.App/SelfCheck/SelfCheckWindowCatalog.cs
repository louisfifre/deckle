using Deckle.Hosting.SelfCheck;

namespace Deckle.App.SelfCheck;

internal static class SelfCheckWindowCatalog
{
    public static readonly SelfCheckWindows Published = new(
        Windows:
            ["settings", "log", "transcribe-rewrite", "paste-to-folder", "hud"],
        WithViews:
            ["settings", "transcribe-rewrite", "paste-to-folder", "hud"],
        OnDemand:
            ["tray-menu"]);
}
