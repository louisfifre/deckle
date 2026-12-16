using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "integration")]
public sealed class ClickSettingTests
{
    // The Explorer click option's registry form (ShellState) is not documented.
    [Fact]
    public void ClickSettingAnswersWithoutThrowingAndStaysSteady()
    {
        bool first = ClickSetting.IsSingleClick();
        bool second = ClickSetting.IsSingleClick();

        Assert.Equal(first, second);
    }
}
