using Deckle.App.SelfCheck;
using Deckle.Hosting.SelfCheck;
using Deckle.Llm.Rewrite;
using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.App;

// ── Self-check: the Rewriting page in both modes of its dictation steps ──────
//
// A fresh data root has "Rewrite dictations" off, and the page then shows
// that one switch: the steps, the timeline and "Rewrite while I speak" would
// never be seen by a review pass. So the run writes example settings of the
// dictation steps (specs/dictation/deckle-dictation.md) into its own root
// before the walk, with "Rewrite while I speak" on, which the walk
// photographs with the steps' fold closed; then it photographs the page with
// the fold open (settings-llm-open), and again with the mode off after two
// gestures on the steps (settings-llm-at-stop): the first step removed, then
// a step added. Only this run's root is written, never the maintainer's.
public partial class App
{
    // The spec's example: a first step from 1,000 in blocks of 600, a second
    // from 4,000 in blocks of 2,000, a third from 12,000 in blocks of 6,000,
    // on two sample profiles (the first, the second, the first). Deckle ships
    // no profile, so the run writes its own two into its root: placeholders
    // with a one-line prompt, never a prompt meant for real use.
    private static void SeedRewritingSample(bool whileSpeaking)
    {
        LlmSettings llm = LlmSettingsService.Instance.Current;
        if (llm.Profiles.Count < 2)
        {
            llm.Profiles =
            [
                new RewriteProfile { Id = "sample-light", Name = "Light", ProviderId = "claude", Model = "claude-haiku-5-5", SystemPrompt = "Sample prompt." },
                new RewriteProfile { Id = "sample-structured", Name = "Structured", ProviderId = "claude", Model = "claude-sonnet-5-5", SystemPrompt = "Sample prompt." },
            ];
        }
        string light = llm.Profiles[0].Id, heavy = llm.Profiles[1].Id;

        llm.Dictation.Enabled = true;
        llm.Dictation.RewriteWhileSpeaking = whileSpeaking;
        llm.Dictation.Steps =
        [
            new RewriteStep { ProfileId = light, FromChars = 1000, BlockChars = 600 },
            new RewriteStep { ProfileId = heavy, FromChars = 4000, BlockChars = 2000 },
            new RewriteStep { ProfileId = light, FromChars = 12000, BlockChars = 6000 },
        ];
        LlmSettingsService.Instance.Save();
    }

    // The page again after the walk left it, seeded with the mode asked,
    // every fold open (CaptureOpenPageAsync).
    private static async Task CaptureRewritingOpenAsync(
        SelfCheckReport report, Settings.SettingsWindow settings, string outputFolder, string captures,
        bool whileSpeaking, string slug, string title, Func<FrameworkElement, Task>? act = null)
    {
        SeedRewritingSample(whileSpeaking);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool loaded = await settings.ShowPageAsync(typeof(Llm.Rewrite.Views.LlmPage));
        long elapsed = clock.ElapsedMilliseconds;
        // The page may already be current, so the navigation above did not
        // reload it: reload the section, so it reads the seeded mode.
        if (settings.CurrentPage is { } page)
            foreach (Llm.Rewrite.Views.LlmDictationSection section in Descendants<Llm.Rewrite.Views.LlmDictationSection>(page))
                section.Reload();

        await CaptureOpenPageAsync(report, settings, outputFolder, captures, loaded, elapsed, slug, title, act);
    }

    // The gestures the person makes, through the buttons' automation peers:
    // the first step's remove button, then "Add a step". From the sample's
    // 1,000, 4,000 and 12,000, the picture must show 4,000 and 12,000, each
    // keeping its own length, then a new step from 24,000.
    private static async Task RemoveFirstStepThenAddOne(FrameworkElement page)
    {
        string removeName = Deckle.Localization.Loc.GetFrom("Deckle.Llm.Rewrite.Views", "LlmStep_RemoveName");
        foreach (Llm.Rewrite.Views.LlmDictationSection section in Descendants<Llm.Rewrite.Views.LlmDictationSection>(page))
        {
            Button? remove = Descendants<Button>(section)
                .FirstOrDefault(button => AutomationProperties.GetName(button) == removeName);
            if (remove is not null) new ButtonAutomationPeer(remove).Invoke();
            await Task.Delay(300);
            if (section.FindName("AddStepButton") is Button add) new ButtonAutomationPeer(add).Invoke();
        }
    }
}
