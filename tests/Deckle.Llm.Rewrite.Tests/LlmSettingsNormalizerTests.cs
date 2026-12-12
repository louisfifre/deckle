using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "unit")]
public sealed class LlmSettingsNormalizerTests
{
    [Fact]
    public void ProfilesWithoutAnIdGetADistinctStableOne()
    {
        LlmSettings settings = LlmSettingsFixtures.WithTwoProfiles();

        bool mutated = LlmSettingsNormalizer.RepairProfileReferences(settings);

        Assert.True(mutated);
        Assert.All(settings.Profiles, profile => Assert.False(string.IsNullOrWhiteSpace(profile.Id)));
        Assert.Equal(settings.Profiles.Count, settings.Profiles.Select(profile => profile.Id).Distinct().Count());
        Assert.False(LlmSettingsNormalizer.RepairProfileReferences(settings));
    }

    // A file from before the master switch went: "off" rewrote no dictation,
    // so the dictations stay as said; the old switch is then cleared, so the
    // next write drops it.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TheOldMasterSwitchFoldsIntoRewriteDictations(bool master, bool dictations)
    {
        var settings = new LlmSettings { Enabled = master };
        settings.Dictation.Enabled = true;

        bool mutated = LlmSettingsNormalizer.Apply(settings);

        Assert.True(mutated);
        Assert.Equal(dictations, settings.Dictation.Enabled);
        Assert.Null(settings.Enabled);
    }

    [Fact]
    public void SettingsWithoutTheOldMasterSwitchKeepRewriteDictations()
    {
        var settings = new LlmSettings();
        settings.Dictation.Enabled = true;

        Assert.False(LlmSettingsNormalizer.FoldMasterSwitch(settings));
        Assert.True(settings.Dictation.Enabled);
    }
}
