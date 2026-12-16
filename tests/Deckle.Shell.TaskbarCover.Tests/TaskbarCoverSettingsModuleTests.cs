using Xunit;

namespace Deckle.Shell.TaskbarCover.Tests;

[Trait("Category", "unit")]
public sealed class TaskbarCoverSettingsModuleTests
{
    [Fact]
    public void TheCoverNestsUnderTheTaskbarNode()
    {
        Assert.Equal("taskbar", TaskbarCoverSettingsModule.Describe(order: 581).ParentId);
    }
}