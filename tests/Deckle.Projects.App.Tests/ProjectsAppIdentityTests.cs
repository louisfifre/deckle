using Deckle.Contributions;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Xunit;

namespace Deckle.Projects.App.Tests;

[Trait("Category", "unit")]
public sealed class ProjectsAppIdentityTests
{
    [Fact]
    public void TheAppHasItsOwnResidentMutex()
    {
        AppIdentity identity = AppIdentity.Create(Program.AppId);

        Assert.Equal(@"Local\Deckle.Projects.Resident", identity.ResidentMutexName);
        Assert.NotEqual(AppIdentity.Suite.ResidentMutexName, identity.ResidentMutexName);
    }

    [Fact]
    public void TheAppKeepsItsDataBelowTheSuiteRootAndItsLogInASubfolder()
    {
        AppRoots roots = AppRoots.For(AppIdentity.Create(Program.AppId), @"C:\Code\suite");

        Assert.Equal(@"C:\Code\suite\apps\projects", roots.UserDataRoot);
        Assert.Equal(@"C:\Code\suite\diagnostics\projects", roots.DiagnosticsDirectory);
    }

    [Fact]
    public void TheCompositionCarriesProjectsAlone()
    {
        Assert.Equal(["projects"], Composition.All.Select(c => c.Id));
    }

    [Fact]
    public void TheCompositionIsAcceptedByTheHost()
    {
        var host = new ContributionHost(Composition.All, new NoWindowServices());

        Assert.Equal(["projects"], host.WindowNames);
        Assert.Empty(host.Descriptors);
    }

    [Fact]
    public void TheSelfCheckWalksTheProjectsWindowWithItsStates()
    {
        ContributedWalk walk = Assert.Single(Composition.Walks);

        Assert.Equal("projects", walk.WindowName);
        Assert.True(walk.HasViews);
    }

    [Fact]
    public void NoActionRunsBeforeTheWindowWasBuilt()
    {
        Assert.Equal(0, new ProjectsContribution().RunsGoingOn);
    }

    private sealed class NoWindowServices : IContributionHostServices
    {
        public Window CreateOrLog(string name, Func<Window> create) => throw new NotSupportedException();
        public void Place(Window window, string name) => throw new NotSupportedException();
        public void ApplyTheme(Window window) => throw new NotSupportedException();
        public void WhenClosed(Window window, Action closed) => throw new NotSupportedException();
        public void WindowOpened(string name) { }
        public string ModuleDirectory(string moduleId) => throw new NotSupportedException();
        public bool IsModulePresent(string moduleId) => true;
        public bool DeveloperModeEnabled => true;
        public void OpenSettingsPage(string pageTag) { }
    }
}
