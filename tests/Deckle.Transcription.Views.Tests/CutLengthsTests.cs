using Deckle.Catalog;
using Xunit;

namespace Deckle.Transcription.Views.Tests;

// The two cut lengths of Dictation > General, shown in seconds over settings
// kept in milliseconds, read from and written to the transcription settings of
// the isolated data root.
[Trait("Category", "integration")]
public sealed class CutLengthsTests : IDisposable
{
    private static SegmenterSettings Stored => TranscriptionSettingsService.Instance.Current.Streaming.Segmenter;

    public CutLengthsTests() => Restore();

    public void Dispose() => Restore();

    private static void Restore()
    {
        Stored.CutSilenceMs = new SegmenterSettings().CutSilenceMs;
        Stored.ParagraphPauseMs = new SegmenterSettings().ParagraphPauseMs;
    }

    private static SettingDescriptor Card(TranscriptionViewModel vm, string labelKey) =>
        vm.CutSettings.Single(d => d.LabelKey == labelKey);

    [Fact]
    public void TheDefaultsAreOneAndFiveSeconds()
    {
        var vm = new TranscriptionViewModel();

        Assert.Equal(1000, new SegmenterSettings().CutSilenceMs);
        Assert.Equal(5000, new SegmenterSettings().ParagraphPauseMs);
        Assert.Equal(1.0, Card(vm, "TranscriptionCutSilenceCard").Default!());
        Assert.Equal(5.0, Card(vm, "TranscriptionParagraphPauseCard").Default!());
        Assert.Equal(1.0, Card(vm, "TranscriptionCutSilenceCard").GetValue());
        Assert.Equal(5.0, Card(vm, "TranscriptionParagraphPauseCard").GetValue());
    }

    [Fact]
    public void LoadReadsTheStoredMilliseconds()
    {
        Stored.CutSilenceMs = 1500;
        Stored.ParagraphPauseMs = 8000;
        var vm = new TranscriptionViewModel();

        vm.Load();

        Assert.Equal(1500, vm.CutSilenceMs);
        Assert.Equal(8000, vm.ParagraphPauseMs);
        Assert.Equal(1.5, Card(vm, "TranscriptionCutSilenceCard").GetValue());
        Assert.Equal(8.0, Card(vm, "TranscriptionParagraphPauseCard").GetValue());
    }

    [Theory]
    [InlineData("TranscriptionCutSilenceCard", 1.2, 1200)]
    [InlineData("TranscriptionParagraphPauseCard", 7.5, 7500)]
    public void ATypedValueIsSavedInMillisecondsAndReadBack(string labelKey, double seconds, int milliseconds)
    {
        var vm = new TranscriptionViewModel();
        vm.Load();

        Card(vm, labelKey).SetValue(seconds);

        int stored = labelKey == "TranscriptionCutSilenceCard" ? Stored.CutSilenceMs : Stored.ParagraphPauseMs;
        Assert.Equal(milliseconds, stored);
        var reloaded = new TranscriptionViewModel();
        reloaded.Load();
        Assert.Equal(seconds, Card(reloaded, labelKey).GetValue());
    }

    [Fact]
    public void ResetRestoresTheDefaults()
    {
        var vm = new TranscriptionViewModel();
        vm.Load();
        vm.CutSilenceMs = 2000;
        vm.ParagraphPauseMs = 12000;

        foreach (SettingDescriptor card in vm.CutSettings) card.SetValue(card.Default!());

        Assert.Equal(1000, Stored.CutSilenceMs);
        Assert.Equal(5000, Stored.ParagraphPauseMs);
    }

    [Theory]
    [InlineData("TranscriptionCutSilenceCard", 0.5, 2.0, 1.0, 1.2)]
    [InlineData("TranscriptionParagraphPauseCard", 3.0, 15.0, 5.0, 7.5)]
    public void TheGrainWritesTheDefaultAndATypedValueExactly(string labelKey, double minimum, double maximum, double fallback, double typed)
    {
        var args = (MagnitudeArgs)Card(new TranscriptionViewModel(), labelKey).Args!;
        Assert.Equal(minimum, args.Minimum);
        Assert.Equal(maximum, args.Maximum);

        double step = MagnitudeGrain.StepFor(args.Minimum, args.Maximum);
        int decimals = MagnitudeGrain.DecimalsFor(step);
        foreach (double value in new[] { fallback, typed })
        {
            Assert.Equal(value, MagnitudeGrain.Snap(value, decimals));
            double detents = (value - args.Minimum) / step;
            Assert.Equal(Math.Round(detents), detents, 9);
        }
    }
}
