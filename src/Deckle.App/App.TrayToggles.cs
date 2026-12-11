using Deckle.Autocorrect;
using Deckle.Catalog;
using Deckle.Input.PrecisionScroll;
using Deckle.Input.Trackpad;
using Deckle.Lighting.Ambient;
using Deckle.Llm.Rewrite;
using Deckle.Shell.TaskbarCover;
using Deckle.Shell.TrayMenu;
using Deckle.Localization;

namespace Deckle.App;

// Each switch only flips and saves the module's Enabled flag; the module's own
// settings observer starts or stops it, exactly as from its Settings page. Ids
// name the switch in logs and stay stable.
public partial class App
{
    private static IReadOnlyList<TrayToggle> BuildTrayToggles(StartupContext context)
    {
        var toggles = new List<TrayToggle>();

        if (context.PrecisionScrollPresent)
        {
            toggles.Add(new(
                "precision-scroll",
                Loc.Get("TrayMenu_PrecisionScroll"),
                () => PrecisionScrollSettingsService.Instance.Current.Enabled,
                () =>
                {
                    var s = PrecisionScrollSettingsService.Instance.Current;
                    s.Enabled = !s.Enabled;
                    PrecisionScrollSettingsService.Instance.Save();
                    DeckleAppSource.Log.TrayToggleChanged("precision-scroll", s.Enabled);
                }));
        }

        if (context.TrackpadPresent)
        {
            toggles.Add(new(
                "trackpad",
                Loc.Get("TrayMenu_Trackpad"),
                () => TrackpadSettingsService.Instance.Current.Enabled,
                () =>
                {
                    var s = TrackpadSettingsService.Instance.Current;
                    s.Enabled = !s.Enabled;
                    TrackpadSettingsService.Instance.Save();
                    DeckleAppSource.Log.TrayToggleChanged("trackpad", s.Enabled);
                }));
        }

        // Always composed, so its switch is always offered.
        toggles.Add(new(
            "taskbar-cover",
            Loc.Get("TrayMenu_TaskbarCover"),
            () => TaskbarCoverSettingsService.Instance.Current.Enabled,
            () =>
            {
                var s = TaskbarCoverSettingsService.Instance.Current;
                s.Enabled = !s.Enabled;
                TaskbarCoverSettingsService.Instance.Save();
                DeckleAppSource.Log.TrayToggleChanged("taskbar-cover", s.Enabled);
            }));

        if (context.AutocorrectPresent)
        {
            toggles.Add(new(
                "autocorrect",
                Loc.Get("TrayMenu_Autocorrect"),
                () => AutocorrectSettingsService.Instance.Current.Enabled,
                () =>
                {
                    bool enabled = AutocorrectSettingsService.Instance.Current.Enabled;
                    AutocorrectSettingsService.Instance.SetEnabled(!enabled);
                    DeckleAppSource.Log.TrayToggleChanged("autocorrect", !enabled);
                }));
        }

        if (context.RewritePresent)
        {
            // "Rewrite dictations", the first switch of the Rewriting page:
            // the page has no master switch any more (2026-12-11).
            toggles.Add(new(
                "rewrite",
                Loc.Get("TrayMenu_Rewrite"),
                () => LlmSettingsService.Instance.Current.Dictation.Enabled,
                () =>
                {
                    var d = LlmSettingsService.Instance.Current.Dictation;
                    d.Enabled = !d.Enabled;
                    LlmSettingsService.Instance.Save();
                    DeckleAppSource.Log.TrayToggleChanged("rewrite", d.Enabled);
                }));
        }

        return toggles;
    }

    // Ambient Light in a group of its own, after the background switches: a
    // visual thing one launches, not a setting left on (Louis, 2026-10-14);
    // the actions follow it at the bottom of the menu.
    private static IReadOnlyList<TrayToggle> BuildTrayFooterToggles(StartupContext context)
    {
        if (!context.AmbientPresent)
            return [];

        return
        [
            new TrayToggle(
                "ambient",
                Loc.Get("TrayMenu_AmbientLight"),
                () => AmbientSettingsService.Instance.Current.Enabled,
                () =>
                {
                    var s = AmbientSettingsService.Instance.Current;
                    s.Enabled = !s.Enabled;
                    AmbientSettingsService.Instance.Save();
                    DeckleAppSource.Log.TrayToggleChanged("ambient", s.Enabled);
                }),
        ];
    }
}
