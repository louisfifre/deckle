using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed partial class RewriteStepTimeline : UserControl
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    private readonly SettingsTimeline _timeline = new();
    private readonly TextBlock _caption = ThemedElement.Create<TextBlock>("Foreground", "TextFillColorSecondaryBrush");

    public RewriteStepTimeline()
    {
        _caption.Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"];
        _caption.TextWrapping = TextWrapping.Wrap;
        Content = new StackPanel { Spacing = 8, Children = { _timeline, _caption } };
    }

    public void Show(StepTimelineLayout layout)
    {
        _timeline.Show(
            layout.LengthChars,
            [.. layout.Steps.SelectMany(step => step.Spans).Select(span => new TimelineBlock(span.FromChars, span.ToChars))],
            [.. layout.Steps.Select(step => new TimelineLabel(step.FromChars, FormatLength(step.FromChars)))],
            [.. layout.Steps.Select(step => new TimelineLabel(step.FromChars, step.Name))],
            string.Join("; ", layout.Steps.Select(step => Describe(step, layout.WhileSpeaking))));
        _caption.Text = Loc.GetFrom(Module, layout.WhileSpeaking ? "LlmTimeline_CaptionWhileSpeaking" : "LlmTimeline_CaptionOnStop");
    }

    private static string Describe(TimelineStep step, bool whileSpeaking) => whileSpeaking
        ? Format("LlmTimeline_StepBlocks_Format", step.Name, Number(step.FromChars), Number(step.ToChars), Number(step.BlockChars))
        : Format("LlmTimeline_StepRange_Format", step.Name, Number(step.FromChars), Number(step.ToChars));

    private static string FormatLength(int chars)
    {
        if (chars == 0) return Number(0);
        if (chars < DictationRewriteSettings.CharsPerMinute)
            return Format("LlmTimeline_LengthUnderMinute_Format", Number(chars));
        int minutes = (int)Math.Round(chars / (double)DictationRewriteSettings.CharsPerMinute);
        return Format("LlmTimeline_Length_Format", Number(chars), minutes);
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.CurrentCulture);

    private static string Format(string key, params object[] values) =>
        string.Format(CultureInfo.CurrentCulture, Loc.GetFrom(Module, key), values);
}
