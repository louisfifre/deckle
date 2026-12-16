using Deckle.Shell;
using Xunit;

namespace Deckle.Shell.Tests;

[Trait("Category", "unit")]
public sealed class HotkeyDesktopPolicyTests
{
    [Fact]
    public void FollowsTheNonSecureScreenSaver() =>
        Assert.True(HotkeyDesktopPolicy.Follows("Screen-saver", screenSaverSecure: false));

    [Fact]
    public void StaysOffTheSecureScreenSaver() =>
        Assert.False(HotkeyDesktopPolicy.Follows("Screen-saver", screenSaverSecure: true));

    [Theory]
    [InlineData("Default")]
    [InlineData("Winlogon")]
    [InlineData("")]
    public void StaysOnEveryOtherDesktop(string desktop) =>
        Assert.False(HotkeyDesktopPolicy.Follows(desktop, screenSaverSecure: false));
}
