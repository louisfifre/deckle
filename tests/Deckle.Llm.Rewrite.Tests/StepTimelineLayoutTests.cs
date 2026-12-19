using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "unit")]
public sealed class StepTimelineLayoutTests
{
    private static DictationRewriteSettings Example(bool whileSpeaking, int firstFrom = 1000) => new()
    {
        Enabled = true,
        RewriteWhileSpeaking = whileSpeaking,
        Steps =
        [
            new RewriteStep { ProfileId = "aff", FromChars = firstFrom, BlockChars = 600 },
            new RewriteStep { ProfileId = "lis", FromChars = 4000, BlockChars = 2000 },
            new RewriteStep { ProfileId = "arr", FromChars = 12000, BlockChars = 6000 },
        ],
    };

    private static string? Name(string id) => id switch
    {
        "aff" => "Affinage",
        "lis" => "Lissage",
        "arr" => "Arrangement",
        _ => null,
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothModesHaveOneRowPerStepAndTheSameScale(bool whileSpeaking)
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(whileSpeaking), Name, transcriptionStreams: true);

        Assert.Equal(["Affinage", "Lissage", "Arrangement"], layout.Rows.Select(row => row.Name));
        Assert.Equal(20000, layout.AxisChars);
        Assert.Equal([0, 10000, 20000], layout.Ticks);
        Assert.Equal(whileSpeaking, layout.WhileSpeaking);
    }

    [Fact]
    public void OffEachRowShowsTheRangeItsStepTakes()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(false), Name, transcriptionStreams: true);

        Assert.Equal(
            [[new TimelineSpan(1000, 4000, false)], [new TimelineSpan(4000, 12000, false)], [new TimelineSpan(12000, 20000, false)]],
            layout.Rows.Select(row => row.Spans.ToArray()));
    }

    [Fact]
    public void OnEachRowShowsItsBlocksAndTheOnesBeforeItsLengthArePale()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(true), Name, transcriptionStreams: true);

        Assert.Equal(
            [
                new TimelineSpan(0, 2000, true), new TimelineSpan(2000, 4000, true),
                new TimelineSpan(4000, 6000, false), new TimelineSpan(6000, 8000, false),
                new TimelineSpan(8000, 10000, false), new TimelineSpan(10000, 12000, false),
            ],
            layout.Rows[1].Spans);
        Assert.Equal(
            [new TimelineSpan(0, 6000, true), new TimelineSpan(6000, 12000, true),
             new TimelineSpan(12000, 18000, false), new TimelineSpan(18000, 20000, false)],
            layout.Rows[2].Spans);
        Assert.Equal(new TimelineSpan(0, 600, true), layout.Rows[0].Spans[0]);
        Assert.Equal(new TimelineSpan(3600, 4000, false), layout.Rows[0].Spans[^1]);
    }

    [Fact]
    public void SwitchingTheModeMovesNoLength()
    {
        var off = StepTimelineLayout.For(Example(false), Name, transcriptionStreams: true);
        var on = StepTimelineLayout.For(Example(true), Name, transcriptionStreams: true);

        Assert.Equal(off.Rows.Select(row => (row.FromChars, row.ToChars)), on.Rows.Select(row => (row.FromChars, row.ToChars)));
    }

    [Fact]
    public void AFirstStepFromZeroRunsFromTheBeginning()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(true, firstFrom: 0), Name, transcriptionStreams: true);

        Assert.Equal(0, layout.Rows[0].FromChars);
        Assert.DoesNotContain(layout.Rows[0].Spans, span => span.Pale);
    }

    [Fact]
    public void WithoutStreamingTranscriptionEveryRowShowsItsRange()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(true), Name, transcriptionStreams: false);

        Assert.False(layout.WhileSpeaking);
        Assert.All(layout.Rows, row => Assert.Single(row.Spans));
    }

    [Fact]
    public void AStepWhoseProfileIsGoneShowsItsId()
    {
        DictationRewriteSettings dictation = Example(false);
        dictation.Steps[2].ProfileId = "gone";

        StepTimelineLayout layout = StepTimelineLayout.For(dictation, Name, transcriptionStreams: true);

        Assert.Equal("gone", layout.Rows[2].Name);
    }
}
[Trait("Category", "unit")]
public sealed class RemoveProfileFromStepsTests
{
    [Fact]
    public void ALaterStepGoesWithItsProfileAndTheFirstStepTakesTheFirstProfileLeft()
    {
        LlmSettings settings = LlmSettingsFixtures.WithTwoProfiles();
        LlmSettingsNormalizer.Apply(settings);
        string first = settings.Profiles[0].Id, second = settings.Profiles[1].Id;
        settings.Dictation.Steps =
        [
            new RewriteStep { ProfileId = first },
            new RewriteStep { ProfileId = first, FromChars = 4000 },
            new RewriteStep { ProfileId = second, FromChars = 8000 },
        ];

        LlmSettingsNormalizer.RemoveProfileFromSteps(settings, first);

        Assert.Equal([second, second], settings.Dictation.Steps.Select(step => step.ProfileId));
        Assert.Equal([0, 8000], settings.Dictation.Steps.Select(step => step.FromChars));
    }
}
