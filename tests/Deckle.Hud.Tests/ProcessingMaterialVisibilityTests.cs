using Deckle.Composition;
using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "unit")]
public sealed class ProcessingMaterialVisibilityTests
{
    [Theory]
    [InlineData(ProcessingVariant.Transcribing)]
    [InlineData(ProcessingVariant.Rewriting)]
    public void WithAnimationsReduced_ProcessingStatesShowNoMaterial(ProcessingVariant variant)
    {
        Assert.False(HudComposition.ProcessingStroke.ShowsMaterial(variant, animationsEnabled: false));
    }

    [Fact]
    public void WithAnimationsReduced_TheRecordingOutlineStillShows()
    {
        Assert.True(HudComposition.ProcessingStroke.ShowsMaterial(
            ProcessingVariant.Recording, animationsEnabled: false));
    }

    [Theory]
    [InlineData(ProcessingVariant.Recording)]
    [InlineData(ProcessingVariant.Transcribing)]
    [InlineData(ProcessingVariant.Rewriting)]
    public void WithAnimationsOn_EveryStateShowsItsMaterial(ProcessingVariant variant)
    {
        Assert.True(HudComposition.ProcessingStroke.ShowsMaterial(variant, animationsEnabled: true));
    }
}
