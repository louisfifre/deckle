using Deckle.Catalog;
using Microsoft.UI.Xaml.Controls;
using Xunit;

namespace Deckle.Shell.Taskbar.Tests;

[Trait("Category", "unit")]
public sealed class TaskbarSettingsModuleTests
{
    [Fact]
    public void TheNodeAnswersToTheIdTheCoverNestsUnder()
    {
        SettingsModuleDescriptor descriptor = TaskbarSettingsModule.Describe(order: 580);

        Assert.Equal("taskbar", TaskbarSettingsModule.ModuleId);
        Assert.Equal(TaskbarSettingsModule.ModuleId, descriptor.Id);
        Assert.Null(descriptor.ParentId);
    }

    [Fact]
    public void ThePageTagResolvesToTheModulePage()
    {
        SettingsModuleDescriptor descriptor = TaskbarSettingsModule.Describe(order: 580);

        Type? page = Type.GetType(descriptor.PageTag);

        Assert.NotNull(page);
        Assert.Equal(typeof(TaskbarPage), page);
        Assert.True(typeof(Page).IsAssignableFrom(page));
        Assert.Equal(TaskbarSettingsModule.ResourceLibrary, page.Assembly.GetName().Name);
        Assert.Equal(TaskbarSettingsModule.ResourceLibrary, descriptor.OwningAssembly);
    }
}