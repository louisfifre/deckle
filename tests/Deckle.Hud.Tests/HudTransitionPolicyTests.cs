using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "unit")]
public sealed class HudTransitionPolicyTests
{
    [Theory]
    [InlineData(HudState.Charging)]
    [InlineData(HudState.Message)]
    public void AppearingFadesIn(HudState to)
    {
        Assert.Equal(HudTransition.FadeIn, HudTransitionPolicy.Choose(HudState.Hidden, to, animationsEnabled: true));
    }

    [Theory]
    [InlineData(HudState.Recording)]
    [InlineData(HudState.Message)]
    public void HidingFadesOut(HudState from)
    {
        Assert.Equal(HudTransition.FadeOut, HudTransitionPolicy.Choose(from, HudState.Hidden, animationsEnabled: true));
    }

    [Theory]
    [InlineData(HudState.Message, HudState.Message)]
    [InlineData(HudState.Rewriting, HudState.Message)]
    [InlineData(HudState.Transcribing, HudState.Message)]
    [InlineData(HudState.Message, HudState.Charging)]
    public void ChangingBetweenAMessageAndAnotherContentCrossFades(HudState from, HudState to)
    {
        Assert.Equal(HudTransition.CrossFade, HudTransitionPolicy.Choose(from, to, animationsEnabled: true));
    }

    [Theory]
    [InlineData(HudState.Charging, HudState.Recording)]
    [InlineData(HudState.Recording, HudState.Transcribing)]
    [InlineData(HudState.Transcribing, HudState.Rewriting)]
    public void TheChronoStepsKeepTheirOwnContent(HudState from, HudState to)
    {
        Assert.Equal(HudTransition.None, HudTransitionPolicy.Choose(from, to, animationsEnabled: true));
    }

    [Theory]
    [InlineData(HudState.Hidden, HudState.Message)]
    [InlineData(HudState.Message, HudState.Hidden)]
    [InlineData(HudState.Rewriting, HudState.Message)]
    [InlineData(HudState.Message, HudState.Message)]
    public void WithAnimationsOffEveryChangeIsInstant(HudState from, HudState to)
    {
        Assert.Equal(HudTransition.None, HudTransitionPolicy.Choose(from, to, animationsEnabled: false));
    }
}
