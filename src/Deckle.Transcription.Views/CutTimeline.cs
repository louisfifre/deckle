using System.Globalization;
using Deckle.Catalog;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Transcription.Views;

public sealed partial class CutTimeline : UserControl
{
    private const string Module = "Deckle.Transcription.Views";
    private const double VoiceSeconds = 2.0;

    private readonly SettingsTimeline _timeline = new();

    public static readonly DependencyProperty CutSilenceMsProperty = DependencyProperty.Register(
        nameof(CutSilenceMs), typeof(double), typeof(CutTimeline), new PropertyMetadata(1000.0, OnValueChanged));

    public static readonly DependencyProperty ParagraphPauseMsProperty = DependencyProperty.Register(
        nameof(ParagraphPauseMs), typeof(double), typeof(CutTimeline), new PropertyMetadata(5000.0, OnValueChanged));

    public CutTimeline()
    {
        Content = _timeline;
        Refresh();
    }

    public double CutSilenceMs
    {
        get => (double)GetValue(CutSilenceMsProperty);
        set => SetValue(CutSilenceMsProperty, value);
    }

    public double ParagraphPauseMs
    {
        get => (double)GetValue(ParagraphPauseMsProperty);
        set => SetValue(ParagraphPauseMsProperty, value);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((CutTimeline)d).Refresh();

    private void Refresh()
    {
        double cut = Seconds(CutSilenceMs), pause = Seconds(ParagraphPauseMs);
        string cutText = Duration(cut), pauseText = Duration(pause);
        double sent = VoiceSeconds + cut;
        double paragraph = sent + VoiceSeconds + pause;
        double end = paragraph + VoiceSeconds;

        _timeline.Show(
            end,
            [new(0, VoiceSeconds), new(sent, sent + VoiceSeconds), new(paragraph, end)],
            [new(sent - cut / 2, cutText), new(paragraph - pause / 2, pauseText)],
            [new(sent, Text("TranscriptionCutTimeline_TextSent")), new(paragraph, Text("TranscriptionCutTimeline_NewParagraph"))],
            string.Format(CultureInfo.CurrentCulture, Text("TranscriptionCutTimeline_Name_Format"), cutText, pauseText));
    }

    private static double Seconds(double milliseconds) => double.IsNaN(milliseconds) ? 0 : Math.Max(0, milliseconds) / 1000.0;

    private static string Duration(double seconds) =>
        string.Format(CultureInfo.CurrentCulture, Text("TranscriptionCutTimeline_Duration_Format"), seconds);

    private static string Text(string key) => Loc.GetFrom(Module, key);
}
