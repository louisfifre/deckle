using System.Globalization;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;

namespace Deckle.Transcription.Views;

// The cut rule drawn on one lane: a voice, a silence of the cut length ending
// where the text is sent, a voice, a pause of the paragraph length ending where
// a new paragraph starts, a voice. It shows and never writes.
public sealed partial class CutTimeline : UserControl
{
    private const string Module = "Deckle.Transcription.Views";
    private const double VoiceSeconds = 2.0;
    private const double DurationTop = 0;
    private const double LaneTop = 22;
    private const double LaneHeight = 14;
    private const double MarkTop = 18;
    private const double MarkBottom = 40;
    private const double LabelTop = 44;

    public static readonly DependencyProperty CutSilenceMsProperty = DependencyProperty.Register(
        nameof(CutSilenceMs), typeof(double), typeof(CutTimeline), new PropertyMetadata(1000.0, OnValueChanged));

    public static readonly DependencyProperty ParagraphPauseMsProperty = DependencyProperty.Register(
        nameof(ParagraphPauseMs), typeof(double), typeof(CutTimeline), new PropertyMetadata(5000.0, OnValueChanged));

    public CutTimeline()
    {
        InitializeComponent();
        Redraw();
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

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((CutTimeline)d).Redraw();

    private void Lane_SizeChanged(object sender, SizeChangedEventArgs e) => Redraw();

    private void Redraw()
    {
        double cut = Seconds(CutSilenceMs);
        double pause = Seconds(ParagraphPauseMs);
        string cutText = Duration(cut), pauseText = Duration(pause);
        CutSilenceText.Text = cutText;
        ParagraphPauseText.Text = pauseText;
        AutomationProperties.SetName(this, string.Format(CultureInfo.CurrentCulture,
            Loc.GetFrom(Module, "TranscriptionCutTimeline_Name_Format"), cutText, pauseText));

        double width = Lane.ActualWidth;
        if (width <= 0) return;
        double scale = width / (3 * VoiceSeconds + cut + pause);
        double x1 = VoiceSeconds * scale;
        double x2 = x1 + cut * scale;
        double x3 = x2 + VoiceSeconds * scale;
        double x4 = x3 + pause * scale;

        Bar(FirstVoice, 0, x1);
        Bar(SecondVoice, x2, x3);
        Bar(ThirdVoice, x4, width);
        Silence(CutSilence, x1, x2);
        Silence(ParagraphPause, x3, x4);
        Mark(TextSentMark, x2);
        Mark(NewParagraphMark, x4);
        Place(CutSilenceText, (x1 + x2) / 2, DurationTop, width);
        Place(ParagraphPauseText, (x3 + x4) / 2, DurationTop, width);
        Place(TextSentLabel, x2, LabelTop, width);
        Place(NewParagraphLabel, x4, LabelTop, width);
    }

    private static double Seconds(double milliseconds) => double.IsNaN(milliseconds) ? 0 : Math.Max(0, milliseconds) / 1000.0;

    private static string Duration(double seconds) =>
        string.Format(CultureInfo.CurrentCulture, Loc.GetFrom(Module, "TranscriptionCutTimeline_Duration_Format"), seconds);

    private static void Bar(Rectangle bar, double from, double to)
    {
        Canvas.SetLeft(bar, from);
        Canvas.SetTop(bar, LaneTop);
        bar.Width = Math.Max(0, to - from);
    }

    private static void Silence(Line line, double from, double to)
    {
        line.X1 = from; line.X2 = to;
        line.Y1 = line.Y2 = LaneTop + LaneHeight / 2;
    }

    private static void Mark(Line line, double x)
    {
        line.X1 = line.X2 = x;
        line.Y1 = MarkTop; line.Y2 = MarkBottom;
    }

    private static void Place(TextBlock text, double centre, double top, double width)
    {
        text.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        double w = text.DesiredSize.Width;
        Canvas.SetLeft(text, Math.Clamp(centre - w / 2, 0, Math.Max(0, width - w)));
        Canvas.SetTop(text, top);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new CutTimelineAutomationPeer(this);

    private sealed partial class CutTimelineAutomationPeer(CutTimeline owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(CutTimeline);

        protected override IList<AutomationPeer> GetChildrenCore() => [];
    }
}
