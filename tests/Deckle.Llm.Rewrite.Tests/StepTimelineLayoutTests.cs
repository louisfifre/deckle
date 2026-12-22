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
    public void BothModesShowEveryStepAtItsLength(bool whileSpeaking)
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(whileSpeaking), Name, transcriptionStreams: true);

        Assert.Equal(
            [("Affinage", 1000, 4000), ("Lissage", 4000, 12000), ("Arrangement", 12000, layout.LengthChars)],
            layout.Steps.Select(step => (step.Name, step.FromChars, step.ToChars)));
        Assert.True(layout.LengthChars > 12000);
        Assert.Equal(whileSpeaking, layout.WhileSpeaking);
    }

    [Fact]
    public void OffEachStepIsOneSpan()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(false), Name, transcriptionStreams: true);

        Assert.All(layout.Steps, step =>
            Assert.Equal([new TimelineSpan(step.FromChars, step.ToChars)], step.Spans));
    }

    [Fact]
    public void OnEachStepIsCutAtTheMultiplesOfItsBlock()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(true), Name, transcriptionStreams: true);

        Assert.Equal(
            [new(1000, 1200), new(1200, 1800), new(1800, 2400), new(2400, 3000), new(3000, 3600), new(3600, 4000)],
            layout.Steps[0].Spans);
        Assert.Equal(
            [new(4000, 6000), new(6000, 8000), new(8000, 10000), new(10000, 12000)],
            layout.Steps[1].Spans);
    }

    [Fact]
    public void WithoutStreamingTranscriptionEachStepIsOneSpan()
    {
        StepTimelineLayout layout = StepTimelineLayout.For(Example(true), Name, transcriptionStreams: false);

        Assert.False(layout.WhileSpeaking);
        Assert.All(layout.Steps, step => Assert.Single(step.Spans));
    }

    [Fact]
    public void ALoneStepFromZeroFillsTheTimeline()
    {
        DictationRewriteSettings dictation = Example(false, firstFrom: 0);
        dictation.Steps.RemoveRange(1, 2);

        StepTimelineLayout layout = StepTimelineLayout.For(dictation, Name, transcriptionStreams: true);

        Assert.True(layout.LengthChars > 0);
        Assert.Equal([new TimelineSpan(0, layout.LengthChars)], layout.Steps[0].Spans);
    }

    [Fact]
    public void AStepWhoseProfileIsGoneShowsItsId()
    {
        DictationRewriteSettings dictation = Example(false);
        dictation.Steps[2].ProfileId = "gone";

        StepTimelineLayout layout = StepTimelineLayout.For(dictation, Name, transcriptionStreams: true);

        Assert.Equal("gone", layout.Steps[2].Name);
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
