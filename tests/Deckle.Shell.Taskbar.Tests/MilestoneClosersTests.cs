using Deckle.TestSupport;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[Trait("Category", "observability")]
public sealed class MilestoneClosersTests
{
    [Fact]
    public void DeckleShellTaskbarSourceRecoveryClosersTravelInTheLog()
    {
        IReadOnlyList<string> outside = ProviderManifest.ClosersOutsideTheLog(
            typeof(DeckleShellTaskbarSource), "TrayPromotionStopped", "WindowsKeyFocusDisarmed", "WindowsKeyInjectionRecovered");

        Assert.Empty(outside);
    }
}