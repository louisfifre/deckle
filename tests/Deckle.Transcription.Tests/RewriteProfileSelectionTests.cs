using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Transcription.Tests;

[Trait("Category", "unit")]
public sealed class RewriteProfileSelectionTests
{
    private static LlmSettings Settings(int firstFrom = 0, bool whileSpeaking = true)
    {
        var settings = new LlmSettings
        {
            Profiles =
            [
                new RewriteProfile { Id = "aff", Name = "Affinage" },
                new RewriteProfile { Id = "lis", Name = "Lissage" },
                new RewriteProfile { Id = "arr", Name = "Arrangement" },
            ],
        };
        settings.Dictation = new DictationRewriteSettings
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
        return settings;
    }

    private static RewriteStepPlan Plan(LlmSettings settings, string? forced = null, bool streaming = true) =>
        RewriteProfileSelection.ForTake(settings, forced, streaming);

    [Theory]
    [InlineData(10, "aff")]
    [InlineData(3999, "aff")]
    [InlineData(4000, "lis")]
    [InlineData(20000, "arr")]
    public void TheHighestStepReachedTakesTheDictation(int chars, string profileId)
    {
        Assert.Equal(profileId, Plan(Settings()).Highest(chars)?.Profile?.Id);
    }

    [Fact]
    public void ADictationBelowTheFirstStepStaysAsSaid()
    {
        RewriteStepPlan plan = Plan(Settings(firstFrom: 1000));

        Assert.Null(plan.Highest(600));
        Assert.Equal("aff", plan.Highest(1500)?.Profile?.Id);
    }

    [Fact]
    public void EachStepCarriesItsBlockSize()
    {
        RewriteStepPlan plan = Plan(Settings());

        Assert.Equal([600, 2000, 6000], plan.Steps.Select(step => step.BlockChars));
        Assert.Equal(600, plan.FirstBlockChars);
        Assert.Equal(6000, plan.Highest(20000)?.BlockChars);
    }

    [Theory]
    [InlineData(3999, "aff")]
    [InlineData(4000, "lis")]
    [InlineData(12000, "arr")]
    public void TheSameStepTakesTheDictationInBothModes(int chars, string profileId)
    {
        Assert.Equal(profileId, Plan(Settings(whileSpeaking: true)).Highest(chars)?.Profile?.Id);
        Assert.Equal(profileId, Plan(Settings(whileSpeaking: false)).Highest(chars)?.Profile?.Id);
    }

    [Fact]
    public void WithRewriteWhileSpeakingOffNothingLeavesBeforeStop()
    {
        Assert.False(Plan(Settings(whileSpeaking: false)).RewritesWhileSpeaking);
        Assert.True(Plan(Settings(whileSpeaking: true)).RewritesWhileSpeaking);
    }

    [Fact]
    public void WithoutStreamingTranscriptionEveryStepRewritesAtStop()
    {
        RewriteStepPlan plan = Plan(Settings(), streaming: false);

        Assert.False(plan.RewritesWhileSpeaking);
        Assert.Equal("lis", plan.Highest(5000)?.Profile?.Id);
    }

    [Fact]
    public void RewriteDictationsOffLeavesNoStep()
    {
        LlmSettings settings = Settings();
        settings.Dictation.Enabled = false;

        Assert.Same(RewriteStepPlan.None, Plan(settings));
    }

    [Fact]
    public void AProfileShortcutRewritesWithItsProfileWhateverTheSteps()
    {
        LlmSettings settings = Settings();
        settings.Dictation.Enabled = false;

        RewriteStepPlan plan = Plan(settings, forced: "arr");

        Assert.Equal("arr", plan.Forced?.Id);
        Assert.Empty(plan.Steps);
        Assert.False(plan.RewritesWhileSpeaking);
    }

    [Fact]
    public void AStepWhoseProfileWasDeletedIsSkippedForTheStepBelow()
    {
        LlmSettings settings = Settings();
        settings.Dictation.Steps[1].ProfileId = "gone";

        RewriteStepPlan plan = Plan(settings);

        Assert.Equal("aff", plan.Highest(5000)?.Profile?.Id);
        Assert.Equal("gone", plan.MissingProfileAbove(5000));
        Assert.Null(plan.MissingProfileAbove(3000));
        Assert.Null(plan.MissingProfileAbove(20000));
    }

    [Fact]
    public void SettingsWithoutStepsLeaveNoStep()
    {
        var settings = new LlmSettings();
        settings.Dictation.Enabled = true;

        Assert.Same(RewriteStepPlan.None, Plan(settings));
    }
}
