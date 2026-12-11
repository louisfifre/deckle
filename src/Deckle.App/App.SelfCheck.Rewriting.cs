using Deckle.App.SelfCheck;
using Deckle.Hosting.SelfCheck;
using Deckle.Llm.Rewrite;
using Deckle.Vision;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.App;

public partial class App
{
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

    private static async Task CaptureRewritingOpenAsync(
        SelfCheckReport report, Settings.SettingsWindow settings, string outputFolder, string captures,
        bool whileSpeaking, string slug, string title, Func<FrameworkElement, Task>? act = null)
    {
        SeedRewritingSample(whileSpeaking);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool loaded = await settings.ShowPageAsync(typeof(Llm.Rewrite.Views.LlmPage));
        long elapsed = clock.ElapsedMilliseconds;
        if (settings.CurrentPage is { } page)
            foreach (Llm.Rewrite.Views.LlmDictationSection section in Descendants<Llm.Rewrite.Views.LlmDictationSection>(page))
                section.Reload();

        await CaptureOpenPageAsync(report, settings, outputFolder, captures, loaded, elapsed, slug, title, act);
    }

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
