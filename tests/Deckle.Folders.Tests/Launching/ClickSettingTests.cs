using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "integration")]
public sealed class ClickSettingTests
{
    // The answer depends on the machine's Explorer options, which a test must
    // not change and whose registry form (ShellState) is not documented: the
    // test holds only that the shell answers, twice alike, without throwing.
    [Fact]
    public void ClickSettingAnswersWithoutThrowingAndStaysSteady()
    {
        bool first = ClickSetting.IsSingleClick();
        bool second = ClickSetting.IsSingleClick();

        Assert.Equal(first, second);
    }
}
