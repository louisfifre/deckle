using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "unit")]
public sealed class LlmResetDefaultsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResetKeepsRewriteDictationsAsSet(bool enabled)
    {
        var current = new LlmSettings();
        current.Dictation.Enabled = enabled;

        LlmSettings fresh = LlmResetDefaults.From(current);

        Assert.Equal(enabled, fresh.Dictation.Enabled);
    }

    [Fact]
    public void ResetRestoresTheOtherValuesToTheirDefaults()
    {
        var current = new LlmSettings();
        current.Dictation.Steps =
        [
            new RewriteStep { ProfileId = "x", BlockChars = 6000 },
            new RewriteStep { ProfileId = "y", FromChars = 4000 },
        ];
        current.Providers.Clear();
        current.Profiles = [new RewriteProfile { Id = "x", Name = "Mine" }];

        LlmSettings fresh = LlmResetDefaults.From(current);

        var defaults = new LlmSettings();
        RewriteStep first = Assert.Single(fresh.Dictation.Steps);
        Assert.Equal(DictationRewriteSettings.DefaultBlockChars, first.BlockChars);
        Assert.Equal("x", first.ProfileId);
        Assert.Equal(defaults.Providers.Count, fresh.Providers.Count);
    }

    [Fact]
    public void ResetKeepsThePersonsProfiles()
    {
        var current = new LlmSettings();
        current.Profiles =
        [
            new RewriteProfile { Id = "a", Name = "Mine", SystemPrompt = "My prompt." },
            new RewriteProfile { Id = "b", Name = "Other", SystemPrompt = "Another." },
        ];

        LlmSettings fresh = LlmResetDefaults.From(current);

        Assert.Equal(["Mine", "Other"], fresh.Profiles.Select(p => p.Name));
        Assert.Equal("My prompt.", fresh.Profiles[0].SystemPrompt);
    }

    [Fact]
    public void AFreshRootShipsNoProfile()
    {
        Assert.Empty(new LlmSettings().Profiles);
    }

    [Fact]
    public void ResetDoesNotWriteIntoTheCurrentSettings()
    {
        var current = new LlmSettings();
        current.Providers.Clear();

        LlmResetDefaults.From(current);

        Assert.Empty(current.Providers);
    }
}
