using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "regression")]
public sealed class HudHidePolicyTests
{
    [Theory]
    [InlineData("Warning")]
    [InlineData("Critical")]
    public void Hide_KeepsAWarningOrErrorMessageOnScreen(string kind)
    {
        Assert.False(HudHidePolicy.ShouldHonorHide(HudState.Message, Enum.Parse<MessageKind>(kind)));
    }

    [Theory]
    [InlineData("Success")]
    [InlineData("Informational")]
    public void Hide_ClearsASuccessOrInformationMessage(string kind)
    {
        Assert.True(HudHidePolicy.ShouldHonorHide(HudState.Message, Enum.Parse<MessageKind>(kind)));
    }

    [Theory]
    [InlineData(HudState.Hidden)]
    [InlineData(HudState.Charging)]
    [InlineData(HudState.Recording)]
    [InlineData(HudState.Transcribing)]
    [InlineData(HudState.Rewriting)]
    public void Hide_AppliesToEveryStateThatIsNotAMessage(HudState state)
    {
        Assert.True(HudHidePolicy.ShouldHonorHide(state, MessageKind.Critical));
        Assert.True(HudHidePolicy.ShouldHonorHide(state, null));
    }
}
