using Deckle.Contributions;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Xunit;

namespace Deckle.Movies.App.Tests;

// What keeps Deckle Movies apart from the published Deckle: its identity decides
// the data root, the log folder and the resident mutex, and its composition
// carries Deckle Movies alone.
[Trait("Category", "unit")]
public sealed class MoviesAppIdentityTests
{
    [Fact]
    public void TheAppHasItsOwnResidentMutex()
    {
        AppIdentity identity = AppIdentity.Create(Program.AppId);

        Assert.Equal(@"Local\Deckle.Movies.Resident", identity.ResidentMutexName);
        Assert.NotEqual(AppIdentity.Suite.ResidentMutexName, identity.ResidentMutexName);
    }

    [Fact]
    public void TheAppKeepsItsDataBelowTheSuiteRootAndItsLogInASubfolder()
    {
        AppRoots roots = AppRoots.For(AppIdentity.Create(Program.AppId), @"C:\Code\suite");

        Assert.Equal(@"C:\Code\suite\apps\movies", roots.UserDataRoot);
        Assert.Equal(@"C:\Code\suite\diagnostics\movies", roots.DiagnosticsDirectory);
    }

    [Fact]
    public void TheCompositionCarriesTheMoviesAndItsWalkAlone()
    {
        Assert.Equal(["movies"], Composition.All.Select(c => c.Id));
        ContributedWalk walk = Assert.Single(Composition.Walks);
        Assert.Equal("movies", walk.WindowName);
        Assert.True(walk.HasViews);
    }

    [Fact]
    public void TheCompositionIsAcceptedByTheHost()
    {
        var host = new ContributionHost(Composition.All, new NoWindowServices());

        Assert.Equal(["movies"], host.WindowNames);
        Assert.Empty(host.Descriptors);
    }

    // The host builds no window until one is asked for, so none of these runs.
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
