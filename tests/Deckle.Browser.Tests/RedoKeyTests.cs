using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class RedoKeyTests
{
    [Theory]
    [InlineData("Z", true, true, false, true)]
    [InlineData("z", true, true, false, true)]
    [InlineData("Y", true, false, false, false)]
    [InlineData("Z", true, false, false, false)]
    [InlineData("Z", false, true, false, false)]
    [InlineData("Z", true, true, true, false)]
    [InlineData("Y", true, true, false, false)]
    public void OnlyCtrlShiftZIsTheRedoTheBrowserAccepts(string key, bool ctrl, bool shift, bool alt, bool accepted) =>
        Assert.Equal(accepted, RedoKey.IsAccepted(new KeyGesture(key, ctrl, shift, alt)));

    [Theory]
    [InlineData("Y", true, false, false, true)]
    [InlineData("y", true, false, false, true)]
    [InlineData("Y", true, true, false, false)]
    [InlineData("Y", true, false, true, false)]
    [InlineData("Y", false, false, false, false)]
    [InlineData("Z", true, true, false, false)]
    public void CtrlYIsRefusedAndNothingElse(string key, bool ctrl, bool shift, bool alt, bool refused) =>
        Assert.Equal(refused, RedoKey.IsRefused(new KeyGesture(key, ctrl, shift, alt)));
}
