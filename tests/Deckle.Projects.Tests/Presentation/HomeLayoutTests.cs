using Xunit;

namespace Deckle.Projects.Tests;

[Trait("Category", "regression")]
public sealed class HomeLayoutTests
{
    [Fact]
    public void WithNoCategoryTheProjectsInNoCategoryShowOnHomeWithoutAFold()
    {
        Assert.False(HomeLayout.FoldsLooseProjects(categoryCount: 0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void WithACategoryTheProjectsInNoCategoryGoInTheFold(int categoryCount)
    {
        Assert.True(HomeLayout.FoldsLooseProjects(categoryCount));
    }
}
